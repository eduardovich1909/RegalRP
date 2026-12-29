// Each member gets its own display time. Time only runs while notifications are visible.
class NotificationQueue {
    constructor(publish,clock=()=>performance.now(),wallClock=()=>Date.now()){
        this.publish=publish;this.clock=clock;this.wallClock=wallClock;this.items=[];this.started=null;this.visible=false;
    }
    emit(){this.publish(this.visible&&this.items.length?this.items[0].payload:false);}
    reset(){this.items=[];this.started=null;this.visible=false;this.publish(false);}
    add(payload,seconds){
        if(!payload||typeof payload.Text!=='string'||!Number.isFinite(seconds)||seconds<=0)return;
        const duration=Math.min(60,seconds)*1000;
        const prior=this.items.find(item=>item.payload.Number===payload.Number&&item.payload.Text===payload.Text);
        if(prior){prior.remaining=duration;prior.payload.ReceivedAt=this.wallClock();if(prior===this.items[0]&&this.visible){this.started=this.clock();this.emit();}return;}
        if(this.items.length>=12)return;
        this.items.push({payload:{...payload,ReceivedAt:this.wallClock()},remaining:duration});
        if(this.visible&&this.items.length===1){this.started=this.clock();this.emit();}
    }
    tick(visible){
        const now=this.clock();
        if(!visible){if(this.visible){if(this.items.length&&this.started!==null)this.items[0].remaining-=Math.max(0,now-this.started);this.started=null;this.visible=false;this.emit();}return;}
        const resumed=!this.visible;this.visible=true;
        if(!this.items.length){this.started=null;return;}
        if(this.started===null){this.started=now;if(this.items[0].remaining>0)this.emit();}
        if(now-this.started>=this.items[0].remaining){this.items.shift();this.started=this.items.length?now:null;this.emit();}
        else if(resumed&&this.started!==now)this.emit();
    }
}
module.exports=NotificationQueue;
