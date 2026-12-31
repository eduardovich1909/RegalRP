import axios from 'axios';
import {displayLink} from 'api/phone-gallery.mjs';

// A screenshot belongs to the exact component that initiated capture. Closing
// the phone/chat or replacing its listener invalidates the eventual upload.
// This also prevents a late completion from being delivered to a new recipient.
let capture=null;
window.regalCameraCaptureBegin=()=>{
    const listener=window.functionList?.cameraLink;
    capture=typeof listener==='function'?{listener,started:false}:null;
};
function isCurrent(shot){return shot!==null&&capture===shot&&window.functionList?.cameraLink===shot.listener;}
function finish(shot,value,message){
    if(!isCurrent(shot)){if(capture===shot)capture=null;return;}
    capture=null;
    try{shot.listener(value);}catch{}
    if(message)window.notificationAdd(4,9,message,3000);
}
window.regalCameraCaptureFailed=()=>finish(capture,false,'Не удалось сохранить фотографию.');

function resize(base64){
    return new Promise((resolve,reject)=>{
        const image=new Image();
        const timer=setTimeout(()=>reject(new Error('image timeout')),6000);
        image.onload=()=>{
            clearTimeout(timer);
            try{
                if(!image.naturalWidth||!image.naturalHeight)throw new Error('invalid image');
                // Preserve original aspect ratio; no crop or stretch.
                const ratio=Math.min(1,640/image.naturalWidth,360/image.naturalHeight);
                const canvas=document.createElement('canvas');canvas.width=Math.max(1,Math.round(image.naturalWidth*ratio));canvas.height=Math.max(1,Math.round(image.naturalHeight*ratio));
                const context=canvas.getContext('2d');context.drawImage(image,0,0,canvas.width,canvas.height);
                resolve(canvas.toDataURL('image/png').replace(/^data:image\/png;base64,/,''));
            }catch(error){reject(error);}
        };
        image.onerror=()=>{clearTimeout(timer);reject(new Error('invalid image'));};
        image.src=base64;
    });
}
window.screenshot_getbase64=async url=>{
    const shot=capture;
    if(!isCurrent(shot)||shot.started)return;
    shot.started=true;
    try{
        if(typeof url!=='string'||!/^http:\/\/screenshots\/\d+\.jpg$/.test(url))throw new Error('invalid screenshot URL');
        const response=await axios.get(url,{responseType:'arraybuffer',timeout:8000});
        if(!isCurrent(shot))return;
        const type=String(response.headers?.['content-type']||'').toLowerCase().split(';')[0];
        if(!['image/jpeg','image/jpg','image/png'].includes(type))throw new Error('invalid screenshot type');
        const image=btoa(new Uint8Array(response.data).reduce((data,byte)=>data+String.fromCharCode(byte),''));
        const base64=await resize(`data:${type};base64,${image}`);
        if(!isCurrent(shot))return;
        if(!document.imgurClientId){finish(shot,false,'Сервис хранения фотографий REGAL RP ещё не подключён.');return;}
        const uploaded=await axios.post('https://api.imgur.com/3/image',{image:base64},{timeout:12000,headers:{'Content-Type':'application/json',Authorization:`Client-ID ${document.imgurClientId}`}});
        const link=displayLink(uploaded.data?.data?.link);
        if(uploaded.status!==200||!link)throw new Error('invalid upload response');
        finish(shot,link);
    }catch{finish(shot,false,'Не удалось сохранить фотографию.');}
    finally{if(capture===shot&&!isCurrent(shot))capture=null;}
};
