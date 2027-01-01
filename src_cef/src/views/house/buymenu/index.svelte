<script>
    import { executeClient } from 'api/rage';
    import { houseType } from 'json/realEstate.js';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './main.sass';
    let { viewData }=$props();
    const isNumber=n=>Number.isSafeInteger(n)&&n>=0;
    function parse(raw){
        try{
            const data=typeof raw==='string'?JSON.parse(raw):raw;
            return data&&isNumber(data.id)&&isNumber(data.type)&&data.type<houseType.length?data:null;
        }catch{return null;}
    }
    let data=$derived(parse(viewData));
    let unowned=$derived(data&&data.owner===undefined&&isNumber(data.price));
    let busy=$state(false);
    $effect(()=>{viewData;busy=false;});
    const money=n=>isNumber(n)?'$ '+String(n).replace(/\B(?=(\d{3})+(?!\d))/g,' '):'—';
    function close(){
        if(busy)return;
        busy=true;executeClient('client.houseinfo.close');
    }
    function action(name){
        if(!unowned||busy)return;
        busy=true;executeClient('client.houseinfo.action',name);
    }
    function onKey(event){
        if(event.repeat)return;
        if(event.key==='Escape'){event.preventDefault();close();}
        else if(unowned&&(event.key==='Enter'||event.code==='KeyE'||event.key.toLowerCase()==='e')){
            event.preventDefault();action(event.key==='Enter'?'buy':'int');
        }
    }
</script>
<svelte:window onkeydown={onKey}/>
<div id="regal-house-buy">
    <div class="house-buy-panel" role="dialog" aria-modal="true" aria-label="Информация о доме">
        <header><h1>{data?'Дом №'+data.id:'Дом'}</h1><button class="house-buy-close" type="button" aria-label="Закрыть" onclick={close} disabled={busy}>ESC</button></header>
        {#if data}
            <div class="house-buy-stats">
                <div><span>Класс</span><strong>{houseType[data.type]}</strong></div>
                {#if isNumber(data.cars)}<div><span>Гаражные места</span><strong>{data.cars}</strong></div>{/if}
                {#if unowned&&isNumber(data.tax)}<div><span>Налог</span><strong>{money(data.tax)}</strong></div>{/if}
                {#if typeof data.owner==='string'&&data.owner}<div><span>Владелец</span><strong>{data.owner.replace(/_/g,' ')}</strong></div>{/if}
                {#if typeof data.door==='boolean'}<div><span>Состояние дверей</span><strong>{data.door?'Закрыты':'Открыты'}</strong></div>{/if}
            </div>
            {#if unowned}
                <div class="house-buy-price"><span>Стоимость</span><strong>{money(data.price)}</strong></div>
                <div class="house-buy-actions">
                    <button class="house-buy-preview" type="button" onclick={()=>action('int')} disabled={busy}><kbd>E</kbd>Посмотреть интерьер</button>
                    <button class="house-buy-purchase" type="button" onclick={()=>action('buy')} disabled={busy}><kbd>ENTER</kbd>Купить дом</button>
                </div>
            {/if}
        {:else}
            <p class="house-buy-empty">Информация недоступна</p>
        {/if}
    </div>
</div>
