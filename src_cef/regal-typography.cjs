/* Normalize only audited text font declarations. Font-face descriptors and
 * non-text fonts are not aliases: they retain their own names and glyph maps. */
const parseValue=require('postcss-value-parser');
const token='var(--regal-ui-font)';
const textFamily=/^(?:proxima nova(?: rg)?|regal inter|regal manrope|inter|arial(?: black)?|helvetica(?: neue)?|tahoma|roboto|gilroy|unineue|rf dewi(?: extended| expanded| condensed)?|tt\s*norms(?:\s*pro)?(?:[- ](?:thin|extralight|light|regular|medium|semibold|bold|extrabold|extrablack|black)(?:italic)?|[- ]italic)?|sf pro display(?: (?:ultra light|ultralight|thin|light|regular|medium|semi bold|semibold|bold|heavy|black)(?: italic)?| italic)?|montserrat(?:[- ]medium)?|freesans|arimo|droid sans|enf|nickainley|sans-serif|system-ui)$/i;
const codeFamily=/^(?:monospace|ui-monospace|monaco|menlo|consolas|courier(?: new)?|source code pro|fira code)$/i;
function families(value){
    const result=[];let part=[];
    for(const node of parseValue(value).nodes){
        if(node.type==='div'&&node.value===','){if(!part.length)return null;result.push(part.join(' '));part=[];}
        else if(node.type==='word'||node.type==='string')part.push(node.value);
        else if(node.type!=='space')return null;
    }
    if(!part.length)return null;result.push(part.join(' '));return result;
}
function textStyle(value){
    const names=families(value);
    if(!names||names.some(name=>codeFamily.test(name))||!textFamily.test(names[0]))return null;
    const primary=names[0].toLowerCase().replace(/[- ]/g,'');
    let weight=null;
    if(/(?:extrablack|black)(?:italic)?$/.test(primary))weight='900';
    else if(/(?:extrabold|heavy)(?:italic)?$/.test(primary))weight='800';
    else if(/semibold(?:italic)?$/.test(primary))weight='600';
    else if(/bold(?:italic)?$/.test(primary))weight='700';
    else if(/medium(?:italic)?$/.test(primary))weight='500';
    else if(/(?:extralight|ultralight)(?:italic)?$/.test(primary))weight='200';
    else if(/light(?:italic)?$/.test(primary))weight='300';
    else if(/thin(?:italic)?$/.test(primary))weight='100';
    return {weight,style:primary.endsWith('italic')?'italic':null};
}
function inFontFace(decl){for(let p=decl.parent;p;p=p.parent)if(p.type==='atrule'&&p.name.toLowerCase()==='font-face')return true;return false;}
function hasDeclaration(decl,property){return decl.parent.nodes.some(n=>n.type==='decl'&&(n.prop.toLowerCase()===property||n.prop.toLowerCase()==='font'));}
function rewriteShorthand(value){
    // Font size/line-height and the optional weight/style prefix must stay
    // byte-for-byte. Find the family suffix at a top-level space boundary.
    const nodes=parseValue(value).nodes;
    for(let i=1;i<nodes.length;i++){
        if(nodes[i-1].type!=='space'||!['word','string'].includes(nodes[i].type))continue;
        const start=nodes[i].sourceIndex;
        const prefix=value.slice(0,start);
        if(!/(?:\d(?:px|pt|pc|em|rem|vh|vw|vmin|vmax|%|ex|ch)|(?:clamp|calc|min|max)\(|\b(?:xx-small|x-small|small|medium|large|x-large|xx-large|smaller|larger)\b)/i.test(prefix))continue;
        if(textStyle(value.slice(start)))return prefix+token;
    }
    return value;
}
function regalTypography(){
    return {postcssPlugin:'regal-typography',Declaration(decl){
        if(inFontFace(decl))return;
        if(decl.prop.toLowerCase()==='font-family'){
            const style=textStyle(decl.value);if(!style)return;
            decl.value=token;
            // Legacy names such as TTNorms-Bold are separate regular-weight
            // faces. Retain intended hierarchy unless CSS explicitly sets it.
            if(style.weight&&!hasDeclaration(decl,'font-weight'))decl.cloneAfter({prop:'font-weight',value:style.weight});
            if(style.style&&!hasDeclaration(decl,'font-style'))decl.cloneAfter({prop:'font-style',value:style.style});
        }else if(decl.prop.toLowerCase()==='font')decl.value=rewriteShorthand(decl.value);
    }};
}
// svelte-loader injects scoped component CSS at runtime (rather than
// sending it through the .css loader). Use the same normalization on those
// style blocks before Svelte adds its scope selectors. Imported CSS/Sass is
// handled by the webpack PostCSS loader.
regalTypography.sveltePreprocess=()=>({
    async style({content,filename}){
        const result=await require('postcss')([regalTypography()]).process(content,{from:filename,map:{inline:false,annotation:false}});
        return {code:result.css,map:result.map?.toJSON()};
    }
});
regalTypography.postcss=true;
module.exports=regalTypography;
