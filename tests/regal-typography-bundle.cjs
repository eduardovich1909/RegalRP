const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const postcss=require('../src_cef/node_modules/postcss');
const root=path.resolve(__dirname,'..');
const css=fs.readFileSync(path.join(root,'client_packages/interface/build/bundle.css'),'utf8');
const ast=postcss.parse(css);
let text=0,shorthand=0,token=false;
const iconFamilies=new Set(),untouched=new Map();
const textLegacy=/^(?:TT\s*Norms|SF Pro Display|Gilroy|RF Dewi|UniNeue|Montserrat|Regal Inter|Regal Manrope|Roboto|Arial|Helvetica|Inter\b|ENF\b|Nickainley|FreeSans|sans-serif)/i;
for (const config of ['webpack.config.js','webpackru.config.js','webpacken.config.js']){
    const source=fs.readFileSync(path.join(root,'src_cef',config),'utf8');
    assert.ok(source.includes('require("./regal-typography.cjs")()'),config+' imported styles');
    assert.ok(source.includes('require("./regal-typography.cjs").sveltePreprocess()'),config+' scoped styles');
}
ast.walkDecls(d=>{
    let p=d.parent;while(p){if(p.type==='atrule'&&p.name==='font-face')return;p=p.parent}
    if(d.prop==='--regal-ui-font'){token=true;assert.match(d.value,/Proxima Nova/);assert.match(d.value,/Regal Inter/);assert.match(d.value,/Arial/)}
    if(d.prop==='font-family'){
        const raw=d.value.trim().replace(/^['"]/,'');
        if(d.value.includes('var(--regal-ui-font)'))text++;
        else {
            untouched.set(d.value,(untouched.get(d.value)||0)+1);
            assert.ok(!textLegacy.test(raw),'unmapped text font '+d.value+' in '+d.parent.selector);
            if(/^(?:inv-item|inventoryicons|phoneicons|hudevoicon|gamemenu|icomoon|houseicon|auth)$/.test(raw.replace(/['"]$/,'')))iconFamilies.add(raw.replace(/['"]$/,''));
        }
    }
    if(d.prop==='font'&&d.value.includes('var(--regal-ui-font)'))shorthand++;
});
assert.ok(token && text>250 && shorthand>50,{token,text,shorthand});
for(const family of ['inv-item','inventoryicons','phoneicons','hudevoicon','gamemenu','icomoon','houseicon','auth'])assert.ok(iconFamilies.has(family),family);
assert.ok(!/url\([^)]*proxima[^)]*\)/i.test(css),'no proprietary font URL baked into distribution');
const chart=fs.readFileSync(path.join(root,'src_cef/src/views/player/hudevo/phonenew/components/property/business/stats.svelte'),'utf8');
assert.match(chart,/fontFamily:\s*["']var\(--regal-ui-font\)["']/,'runtime chart selects shared family');
console.log('PASS actual CEF bundle typography:',text,'text font-family declarations,',shorthand,'text shorthand,',iconFamilies.size,'checked icon maps preserved');
console.log('Untouched compiled family audit:',JSON.stringify([...untouched.keys()].sort()));
