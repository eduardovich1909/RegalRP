import {getContext} from 'svelte';
import rpc from 'rage-rpc';
import {executeClient as direct} from 'api/rage';
export function propertyBridge(){
    const session=getContext('regal-property-session');
    const tablet=Number.isSafeInteger(session)&&session>0;
    const executeClientToGroup=(name,...args)=>{
        if(!tablet)return direct('client.phone.'+name,...args);
        if(name==='close')return direct('client.tablet.close',session);
        return direct('client.tablet.property.action',session,name,...args);
    };
    const executeClientAsyncToGroup=(name,...args)=>window.mp===undefined?Promise.resolve(null):tablet?
        rpc.callClient('rpc.tablet.property.read',[session,name,...args]):rpc.callClient('rpc.phone.'+name,...args);
    const executeClient=(name,...args)=>{
        if(!tablet)return direct(name,...args);
        if(name.startsWith('client.phone.'))return executeClientToGroup(name.slice('client.phone.'.length),...args);
        if(name==='gps.pointDefault'&&['house','biz'].includes(args[0]))return direct('client.tablet.property.gps',session,args[0],args[1]);
        if(name==='gps.name'&&args[0]==='Мебельный магазин')return direct('client.tablet.property.gps',session,args[0]);
    };
    const focus=focused=>tablet?direct('client.tablet.property.inputFocus',session,focused):direct('client.phone.inputFocus',focused);
    const modal=open=>{if(tablet)direct('client.tablet.property.modal',session,open);};
    const taxi=()=>{if(tablet)direct('client.tablet.property.taxi',session);};
    return {tablet,taxi,executeClient,executeClientToGroup,executeClientAsyncToGroup,modal,onInputFocus:()=>focus(true),onInputBlur:()=>focus(false)};
}
