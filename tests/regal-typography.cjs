const assert=require("node:assert/strict");
const postcss=require("../src_cef/node_modules/postcss");
const typography=require("../src_cef/regal-typography.cjs");
function normalize(css){return postcss([typography()]).process(css,{from:undefined}).css}
const input=`
@font-face{font-family:"TTNorms-Regular";src:url("fallback.ttf")}
.body{font-family:'TTNorms-Regular'}
.strong{font-family:'TTNorms-Bold'}
.weighted{font-family:'SF Pro Display Medium';font-weight:650}
.italic{font-family:'TTNorms-BoldItalic'}
.shorthand{font:700 clamp(12px,2vw,18px)/1.25 'Regal Inter',Inter,Arial,sans-serif}
.legacy{font:400 13px Arial,Tahoma,sans-serif}
.typed{font-family:Monaco,Menlo,Consolas,"Courier New",monospace!important}
.glyph{font-family:'inventoryicons'!important}
.icon:before{font-family:'inv-item'}
.glyph2{font:400 18px hudevoicon}
.inherit{font:inherit;font-family:inherit}
.engine{font-family:'UnrecognizedDigital'}
`;
const output=normalize(input);
const ast=postcss.parse(output),rule=name=>ast.nodes.find(n=>n.selector===name), decl=(name,prop)=>rule(name).nodes.find(n=>n.prop===prop);
assert.equal(ast.nodes[0].nodes[0].value,'"TTNorms-Regular"','font face descriptor preserved');
for (const s of ['.body','.strong','.weighted','.italic']) assert.equal(decl(s,'font-family').value,'var(--regal-ui-font)');
assert.equal(decl('.strong','font-weight').value,'700');
assert.equal(decl('.weighted','font-weight').value,'650','explicit weight wins');
assert.equal(decl('.italic','font-weight').value,'700');
assert.equal(decl('.italic','font-style').value,'italic');
assert.equal(decl('.shorthand','font').value,'700 clamp(12px,2vw,18px)/1.25 var(--regal-ui-font)');
assert.equal(decl('.legacy','font').value,'400 13px var(--regal-ui-font)');
assert.equal(decl('.typed','font-family').value,'Monaco,Menlo,Consolas,"Courier New",monospace');
assert.equal(decl('.typed','font-family').important,true);
assert.equal(decl('.glyph','font-family').value,"'inventoryicons'");
assert.equal(decl('.glyph','font-family').important,true);
assert.equal(decl('.icon:before','font-family').value,"'inv-item'");
assert.equal(decl('.glyph2','font').value,'400 18px hudevoicon');
assert.equal(decl('.inherit','font').value,'inherit');
assert.equal(decl('.inherit','font-family').value,'inherit');
assert.equal(decl('.engine','font-family').value,"'UnrecognizedDigital'");
assert.equal(normalize(output),output,'idempotent');
console.log('PASS central typography preserves descriptors, explicit weights, shorthand dimensions, code, glyphs and unknown special fonts');

(async()=>{const result=await typography.sveltePreprocess().style({content:".scope{font-family:'TTNorms-Bold'}",filename:'component.svelte'});assert.match(result.code,/font-family:var\(--regal-ui-font\)/);assert.match(result.code,/font-weight:700/);console.log('PASS the shared normalizer also transforms Svelte runtime-injected scoped styles');})().catch(err=>{console.error(err);process.exitCode=1});
