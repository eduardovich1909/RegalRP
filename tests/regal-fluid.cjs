const assert=require('node:assert/strict');
const fs=require('node:fs');const path=require('node:path');
const sass=require('../src_cef/node_modules/sass');const postcss=require('../src_cef/node_modules/postcss');
const fluid=require('../src_cef/regal-fluid.cjs');
// Independently pin every legacy breakpoint and factor, including the
// intentionally overlapping 3500px height bands (last match wins).
const expected=[
[0,799,0,Infinity,.45],[800,999,0,Infinity,.5],[1000,1151,0,Infinity,.645],[1152,1259,0,Infinity,.685],[1260,1349,0,Infinity,.75],[1350,1429,0,Infinity,.7],[1430,1589,0,Infinity,.85],[1590,1899,0,909,.8],[1590,1899,910,Infinity,.95],[1900,2199,0,Infinity,1],[2200,2599,0,1100,1],[2200,2599,1101,1399,1.25],[2200,2599,1400,Infinity,1.35],[2600,3499,0,Infinity,1.3],[3500,4999,0,1209,1.25],[3500,4999,0,1609,1.65],[3500,4999,1610,Infinity,2],[5000,5999,0,1609,1.65],[5000,5999,1610,Infinity,2.25],[6000,Infinity,0,Infinity,3.15]];
const toBand=([lo,hi,hlo,hhi,s])=>[[lo&&`(min-width: ${lo}px)`,Number.isFinite(hi)&&`(max-width: ${hi}px)`,hlo&&`(min-height: ${hlo}px)`,Number.isFinite(hhi)&&`(max-height: ${hhi}px)`].filter(Boolean).join(' and '),s];
assert.deepEqual(fluid.bands,expected.map(toBand));
const fixture=`\n.x, .y\n  width: 23px\n  @include fluid("width", 80)\n  height: 17px\n  @include fluid("border", 2, "solid red !important")\n  @include fluid("margin-left", -5.5)\n  width: 35px\n  &::before\n    @include fluid("font-size", 7.5)\n  @media (max-width: 999px)\n    @include fluid("padding-top", 16)\n  @include fluid("width", 100, "!important")\n  &.override\n    width: 75px !important\n`;
const old='@mixin fluid($property,$size,$suffix: "")\n'+expected.map(toBand).map(([m,s])=>`  @media ${m}\n    #{$property}: #{$size * ${s} * 1px} #{$suffix}`).join('\n')+'\n';
const source=fs.readFileSync(path.resolve(__dirname,'../src_cef/src/views/assets/css/main.sass'),'utf8');
const compile=s=>sass.compileString(s+fixture,{syntax:'indented',logger:sass.Logger.silent}).css;
const baseline=postcss.parse(compile(old));
const optimized=postcss([fluid()]).process('@regal-fluid-scales;\n'+compile(source),{from:undefined}).root;
// Model exact MQ activation including fractional boundaries. Preserve the
// active declaration stream (selector, property, value, priority, order),
// eliminating only consecutive overwritten same-property duplicates from
// the overlapping legacy band. All other cascade decisions stay with CEF.
function matches(q,w,h){return q.split(',').some(clause=>[...clause.matchAll(/\((min|max)-(width|height):\s*(\d+)px\)/g)].every(([,op,dim,n])=>op==='min'?(dim==='width'?w:h)>=+n:(dim==='width'?w:h)<=+n));}
function flatten(root,w,h){
 const active=expected.filter(([a,b,c,d])=>w>=a&&w<=b&&h>=c&&h<=d).at(-1)?.[4];const output=[];
 const visit=container=>{for(const r of container.nodes){if(r.type==='atrule'){if(r.name==='media'&&matches(r.params,w,h))visit(r);else if(r.name!=='media')throw Error('Unexpected at-rule '+r.name);continue;}if(r.type!=='rule'||r.selector===':root')continue;for(const d of r.nodes){if(d.type!=='decl')continue;let value=d.value.trim().replace(/calc\((-?[\d.]+)px \* var\(--regal-ui-scale\)\)/g,(_,n)=>`${Number((+n*active).toFixed(8))}px`);const item=[r.selector,d.prop,value,d.important===true];const last=output.at(-1);if(last&&last[0]===item[0]&&last[1]===item[1]&&last[3]===item[3])output.pop();output.push(item);}}};visit(root);return output;
}
const widths=[640,799,799.1,799.9,800,999,999.5,1000,1151,1151.5,1152,1259,1259.5,1260,1349,1349.5,1350,1429,1429.5,1430,1589,1589.5,1590,1899,1899.5,1900,2199,2199.5,2200,2599,2599.5,2600,3499,3499.5,3500,4999,4999.5,5000,5999,5999.5,6000,7680];
const heights=[720,909,909.5,910,1100,1100.5,1101,1209,1209.5,1210,1399,1399.5,1400,1440,1609,1609.5,1610,2160];
for(const w of widths)for(const h of heights)assert.deepEqual(flatten(optimized,w,h),flatten(baseline,w,h),`${w}×${h}`);
assert.ok(optimized.toString().includes('var(--regal-ui-scale)'),'fluid must use shared scale');
assert.ok(!optimized.toString().includes('--regal-fluid-marker'),'compile marker must be absent');
assert.throws(()=>postcss([fluid()]).process('@supports (--regal-fluid-marker: 1) and (display: grid) {.a{width:3px}}',{from:undefined}).css,/Unprocessed fluid marker/);
console.log(`PASS fluid exact active declarations for ${widths.length*heights.length} resolution/boundary combinations, mixed declarations and !important`);

const built=path.resolve(__dirname,'../client_packages/interface/build/bundle.css');
if(fs.existsSync(built)){
 const css=fs.readFileSync(built,'utf8');const bytes=Buffer.byteLength(css), media=(css.match(/@media\b/g)||[]).length;
 assert.ok(bytes<=6*1024*1024,`CEF CSS ${bytes} bytes exceeds 6 MiB budget`);
 assert.ok(media<=10500,`CEF CSS ${media} media blocks exceeds 10500 budget`);
 assert.ok(!css.includes('--regal-fluid-marker')&&!css.includes('@regal-fluid-scales'),'no compile marker reaches CEF');
 console.log('PASS production CSS budget:',bytes,'bytes,',media,'media blocks');
}
