import {writable} from 'svelte/store';
import {projectOnlineReward} from 'api/online-reward.mjs';
export const onlineReward=writable(null);
window.onlineRewardStore={
    set(raw){
        try{
            const value=JSON.parse(raw);
            const state=projectOnlineReward(value?.state,value?.state?.uuid);
            onlineReward.set(state&&typeof value?.pinned==='boolean'?{state,pinned:value.pinned}:null);
        }catch{onlineReward.set(null);}
    }
};
