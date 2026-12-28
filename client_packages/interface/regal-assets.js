(function (global) {
    "use strict";
    const files = new Set(Array.isArray(global.regalCloudFiles) ? global.regalCloudFiles : []);
    const fallback = "cloud/fallback/image.svg";
    document.cloud = "cloud/";
    // Do not contact obsolete project hosts, including URLs in old saved data.
    const obsolete = /(^|\.)(?:ragemp[.]pro|redage[.]net|praleska[.]pro)$/i;
    const safePath = path => /^[a-zA-Z0-9_./ -]+$/.test(path) && !path.split('/').some(s => !s || s === '.' || s === '..');
    function cloudPath(value) {
        if(typeof value !== "string") return null;
        const clean=value.replace(/^\.\//,"");
        if(clean.startsWith("cloud/")) return clean.slice(6);
        if(/^package:\/\/interface\/cloud\//i.test(clean))return clean.slice("package://interface/cloud/".length);
        try {
            const url=new URL(value,location.href);
            if((obsolete.test(url.hostname)||url.origin===location.origin)&&url.pathname.includes("/cloud/"))
                return decodeURIComponent(url.pathname.split("/cloud/").slice(1).join("/cloud/"));
        } catch (_) {}
        return null;
    }
    function image(value) {
        if(!value||typeof value!=="string")return "";
        const path=cloudPath(value);
        if(path!==null)return safePath(path)&&files.has(path)?"cloud/"+path:fallback;
        try {
            const url=new URL(value,location.href);
            if(obsolete.test(url.hostname))return fallback;
            // Keep normal local package paths and legitimate user-submitted HTTPS images;
            // reject untrusted CSS delimiters and executable schemes.
            if(/[\u0000-\u0020"'()\\]/.test(value))return fallback;
            if(url.protocol==="https:"||url.protocol==="data:"&&value.startsWith("data:image/")||
                url.protocol==="blob:"||url.protocol==="package:"&&url.hostname==="interface"||
                url.origin===location.origin&&["http:","https:"].includes(url.protocol))return value;
        }catch(_){}
        return fallback;
    }
    function media(value) {
        const path=cloudPath(value);
        return path!==null&&safePath(path)&&files.has(path)?"cloud/"+path:"";
    }
    const radioStations=Array.from({length:6},(_,i)=>{
        for(const extension of ["ogg","mp3","wav","m4a"]) {
            const candidate="radio/station-"+(i+1)+"."+extension;
            if(files.has(candidate))return "cloud/"+candidate;
        }
        return "";
    });
    global.regalAssets=Object.freeze({image,media,radioStations:Object.freeze(radioStations),has:path=>safePath(path)&&files.has(path)});
    // Dynamic legacy cloud backgrounds are not all module imports. Convert
    // missing local resources to the same neutral image and disable missing
    // videos/audio, without ever redirecting to a remote service.
    function patch(element) {
        if(!(element instanceof Element))return;
        if(element.matches("img,video,audio,source")) {
            const src=element.getAttribute("src");
            if(src) {
                const kind=element.tagName==="IMG";
                const path=cloudPath(src);
                let old=false;
                try{old=obsolete.test(new URL(src,location.href).hostname);}catch(_){}
                if(path!==null||old) {
                    const next=kind?image(src):media(src);
                    if(next!==src)next?element.setAttribute("src",next):element.removeAttribute("src");
                }
            }
        }
        if(element.style&&element.style.backgroundImage) {
            const current=element.style.backgroundImage;
            const next=current.replace(/url\(\s*["']?([^)"']+)["']?\s*\)/g,(part,src)=>{
                let old=false;try{old=obsolete.test(new URL(src,location.href).hostname);}catch(_){}
                if(cloudPath(src)===null&&!old)return part;
                return 'url("'+image(src)+'")';
            });
            if(next!==current) {
                // CSSOM may normalize quoting; compare semantically by reading the actual attribute.
                const probe=document.createElement("span");probe.style.backgroundImage=next;
                if(probe.style.backgroundImage!==current)element.style.backgroundImage=next;
            }
        }
    }
    function tree(element) {
        patch(element);
        if(element instanceof Element)element.querySelectorAll("img,video,audio,source,[style]").forEach(patch);
    }
    new MutationObserver(records=>{
        for(const record of records) {
            if(record.type==="attributes")patch(record.target);
            else record.addedNodes.forEach(tree);
        }
    }).observe(document.documentElement,{subtree:true,childList:true,attributes:true,attributeFilter:["src","style"]});
    document.addEventListener("error",event=>{
        const el=event.target;
        if(el instanceof HTMLImageElement&&cloudPath(el.getAttribute("src"))!==null&&el.getAttribute("src")!==fallback)el.src=fallback;
    },true);
})(window);
