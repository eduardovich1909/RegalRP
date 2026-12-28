#!/usr/bin/env node
// Apply only explicit HTML warnings from a full webpack log. Svelte's AST,
// not a regex over interpolated attributes, determines the text edit.
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import assert from 'node:assert/strict';

const [rootArg, logArg, compilerPackage, flag] = process.argv.slice(2);
if (!rootArg || !logArg || !compilerPackage || !['--check', '--apply'].includes(flag)) {
    throw new Error('Usage: node tests/fix-cef-html.mjs <src_cef-dir> <webpack-log> <installed-src_cef/package.json> --check|--apply');
}
const root = path.resolve(rootArg);
const { parse } = createRequire(path.resolve(compilerPackage))('svelte/compiler');
const log = fs.readFileSync(logArg, 'utf8');
const diagnostics = new Map();
// Use explicit final-line anchoring instead of $ with multiline+dotall.
const blocks = log.split(/(?=^WARNING[^\n]*\n)/m);
for (const block of blocks) {
    if (!block.startsWith('WARNING')) continue;
    const code = block.match(/^(element_invalid_self_closing_tag|element_implicitly_closed):/m)?.[1];
    if (!code) continue;
    const location = block.match(/^([^\n]*src\/[^\n]*\.svelte):(\d+):(\d+)$/m);
    if (!location) throw new Error(`Missing diagnostic location: ${block.slice(0,200)}`);
    const relative = location[1].slice(location[1].lastIndexOf('src/'));
    const filename = path.resolve(root, relative);
    if (!filename.startsWith(root + path.sep)) throw new Error('Unexpected diagnostic file');
    const key = `${relative}:${location[2]}:${location[3]}:${code}`;
    if (!diagnostics.has(filename)) diagnostics.set(filename, new Map());
    diagnostics.get(filename).set(key, {code, line:Number(location[2]), column:Number(location[3]),
        tag: code==='element_invalid_self_closing_tag' ? block.match(/use `<([a-z][a-z0-9-]*)/i)?.[1] : null});
}
const allowed = new Set(['div','span','i','li','textarea','button']);
const implicit = new Set(['span','p','blockquote']);
let count = 0;
function svelteAst(source) {
    // Sass syntax is external to this HTML fix. Mask only the style body,
    // preserving exact UTF-16 offsets and newlines for the Svelte parser.
    const masked = source.replace(/<style\b[^>]*>([\s\S]*?)<\/style\s*>/g, (all,body) =>
        all.replace(body,body.replace(/[^\r\n]/g,' ')));
    return parse(masked,{modern:true});
}
function nodes(ast) {
    const result = [];
    const visited = new WeakSet();
    function walk(node) {
        if (!node || typeof node !== 'object' || visited.has(node)) return;
        visited.add(node);
        if (node.type==='RegularElement') result.push(node);
        for (const child of Object.values(node)) walk(child);
    }
    walk(ast.fragment);
    return result;
}
function structure(ast) {
    return JSON.stringify(ast.fragment,(key,value)=>['start','end','loc','metadata'].includes(key)?undefined:value);
}
for (const [filename, sites] of diagnostics) {
    const source=fs.readFileSync(filename,'utf8');
    const ast=svelteAst(source);
    const elements=nodes(ast);
    const starts=[0];for(let i=0;i<source.length;i++) if(source[i]==='\n') starts.push(i+1);
    const edits=[];
    for (const [key,site] of sites) {
        const offset=starts[site.line-1]+site.column;
        const element=elements.find(n=>n.start===offset);
        assert(element, `No exact regular HTML element at ${key}`);
        if(site.code==='element_invalid_self_closing_tag') {
            assert(allowed.has(element.name)&&element.name===site.tag,`Unexpected HTML tag at ${key}`);
            assert(source.slice(element.end-2,element.end)==='/>'&&element.fragment.nodes.length===0,`Not an empty self-closing element at ${key}`);
            const start=source[element.end-3]===' '?element.end-3:element.end-2;
            edits.push({start,end:element.end,text:`></${element.name}>`});
        } else {
            assert(implicit.has(element.name),`Unexpected implicitly closed ${element.name} at ${key}`);
            assert(source[element.end]==='<'&&!source.slice(element.start,element.end).endsWith(`</${element.name}>`),`Unexpected auto-close boundary at ${key}`);
            edits.push({start:element.end,end:element.end,text:`</${element.name}>`});
        }
        count++;
    }
    edits.sort((a,b)=>b.start-a.start);
    let changed=source;
    for(const edit of edits)changed=changed.slice(0,edit.start)+edit.text+changed.slice(edit.end);
    assert.equal(structure(svelteAst(changed)),structure(ast),`Parsed markup semantics changed: ${filename}`);
    if(flag==='--apply')fs.writeFileSync(filename,changed);
}
console.log(`${count} exact HTML diagnostics in ${diagnostics.size} components; ${flag==='--apply'?'updated':'validated'}; parsed component structure preserved.`);
