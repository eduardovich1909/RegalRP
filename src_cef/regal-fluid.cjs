const postcss=require('postcss');
// Shared exact legacy viewport partitions. They are intentionally NOT filled
// at fractional gaps; an original @media declaration does not apply there.
const bands=[
['(max-width: 799px)',.45],['(min-width: 800px) and (max-width: 999px)',.5],['(min-width: 1000px) and (max-width: 1151px)',.645],['(min-width: 1152px) and (max-width: 1259px)',.685],['(min-width: 1260px) and (max-width: 1349px)',.75],['(min-width: 1350px) and (max-width: 1429px)',.7],['(min-width: 1430px) and (max-width: 1589px)',.85],['(min-width: 1590px) and (max-width: 1899px) and (max-height: 909px)',.8],['(min-width: 1590px) and (max-width: 1899px) and (min-height: 910px)',.95],['(min-width: 1900px) and (max-width: 2199px)',1],['(min-width: 2200px) and (max-width: 2599px) and (max-height: 1100px)',1],['(min-width: 2200px) and (max-width: 2599px) and (min-height: 1101px) and (max-height: 1399px)',1.25],['(min-width: 2200px) and (max-width: 2599px) and (min-height: 1400px)',1.35],['(min-width: 2600px) and (max-width: 3499px)',1.3],['(min-width: 3500px) and (max-width: 4999px) and (max-height: 1209px)',1.25],['(min-width: 3500px) and (max-width: 4999px) and (max-height: 1609px)',1.65],['(min-width: 3500px) and (max-width: 4999px) and (min-height: 1610px)',2],['(min-width: 5000px) and (max-width: 5999px) and (max-height: 1609px)',1.65],['(min-width: 5000px) and (max-width: 5999px) and (min-height: 1610px)',2.25],['(min-width: 6000px)',3.15]];
const guard=bands.map(x=>x[0]).join(', ');
const marker='(--regal-fluid-marker: 1)';
function isMarker(n){return n.type==='atrule'&&n.name==='supports'&&n.params===marker;}
// Sass's nested @supports marker preserves the old mixed-decl ordering; the
// plugin merges only adjacent markers and retains every other node in order.
function rewrite(container){
    const nodes=[...container.nodes];
    for(let i=0;i<nodes.length;i++){
        const n=nodes[i];
        if(!isMarker(n)){if(n.nodes)rewrite(n);continue;}
        n.name='media';n.params=guard;
        let j=i+1;
        while(j<nodes.length&&isMarker(nodes[j])){
            const other=nodes[j++];
            // Preserve declaration and selector order, including !important.
            for(const rule of [...other.nodes]){
                if(rule.type==='rule'&&n.last?.type==='rule'&&rule.selector===n.last.selector&&rule.nodes.every(d=>d.type==='decl')&&n.last.nodes.every(d=>d.type==='decl'))n.last.append(...rule.nodes);
                else n.append(rule);
            }
            other.remove();
        }
        i=j-1;
    }
}
function fluid(){return {postcssPlugin:'regal-fluid',Once(root){
    root.walkAtRules('regal-fluid-scales',rule=>{
        if(rule.parent!==root||rule.params||rule.nodes)throw rule.error('Expected a top-level @regal-fluid-scales;');
        for(const [params,scale] of bands){
            const media=postcss.atRule({name:'media',params});
            const declaration=postcss.decl({prop:'--regal-ui-scale',value:String(scale)});
            media.append(postcss.rule({selector:':root',nodes:[declaration]}));
            rule.before(media);
        }
        rule.remove();
    });
    rewrite(root);
    // Fail closed on new Sass nesting patterns (e.g. merged @supports).
    root.walkAtRules('supports',rule=>{if(rule.params.includes('--regal-fluid-marker'))throw rule.error('Unprocessed fluid marker');});
}};}
fluid.bands=bands;fluid.guard=guard;fluid.postcss=true;module.exports=fluid;
