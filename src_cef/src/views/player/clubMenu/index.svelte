<script>
    import {onMount,onDestroy} from 'svelte';
    import {executeClient} from 'api/rage';
    import {addListernEvent} from 'api/functions';
    import {allowed,artPath,typeFor} from 'api/club-menu.mjs';
    import CompactMenu from 'components/regalCompactMenu/index.svelte';
    import './club-menu.css';
    export let session;
    export let catalog;
    let index=0,focusKey='drink',stockOpen=false,pending=false,closing=false,submitTimer=null,missingArt=[];
    const lastKeys=new Map();
    const actionFor={buy:0,take:1,craft:2,price:3};
    // Tones are based on the actual approved packaged bottle/label art, not
    // guessed product properties or generated backdrops.
    const tones={20:'citrus',21:'berry',22:'silver',23:'amber',24:'emerald',25:'copper',26:'olive',27:'clear',28:'red',29:'copper',30:'amber',31:'copper'};
    const money=n=>'$ '+String(n).replace(/\B(?=(\d{3})+(?!\d))/g,' ');
    $: product=catalog.products[index];
    $: focusables=['drink',...(catalog.owner?['stock','take','craft']:[]),...(catalog.canSetPrice?['price']:[]),'buy','close'];
    $: if(!focusables.includes(focusKey))focusKey='drink';
    $: if(!catalog.owner)stockOpen=false;
    function focus(key){focusKey=key;}
    function choose(i){index=i;focus('drink');}
    function step(delta){choose((index+delta+catalog.products.length)%catalog.products.length);}
    function imageFor(itemId){const path=artPath(itemId);return path&&window.regalAssets?.has(path)?window.regalAssets.image('cloud/'+path):null;}
    function markMissing(itemId){if(!missingArt.includes(itemId))missingArt=[...missingArt,itemId];}
    function selectFocus(delta){focus(focusables[(focusables.indexOf(focusKey)+delta+focusables.length)%focusables.length]);}
    function close(){if(closing)return;closing=true;executeClient('client.club.close',session);}
    function submit(key){
        focus(key);if(closing||pending)return;
        const action=actionFor[key],selected=action===3?0:index;
        if(!allowed(catalog,action,selected))return;
        pending=true;clearTimeout(submitTimer);submitTimer=setTimeout(()=>pending=false,300);
        if(action===3){closing=true;}
        executeClient('client.club.action',session,action,selected);
    }
    function activate(){
        if(focusKey==='close')close();else if(focusKey==='stock')stockOpen=!stockOpen;else if(Object.prototype.hasOwnProperty.call(actionFor,focusKey))submit(focusKey);
    }
    function keyAction(key,source){
        const now=Date.now(),previous=lastKeys.get(key);
        // The same physical keyboard event can reach both CEF and the native
        // controller bridge. Only cross-source duplicates are suppressed;
        // distinct rapid releases from one input source remain responsive.
        if(previous&&previous.source!==source&&now-previous.at<350)return;
        lastKeys.set(key,{source,at:now});
        if(key==='Escape'){close();return;}
        if(closing)return;
        if(key==='ArrowUp')selectFocus(-1);else if(key==='ArrowDown')selectFocus(1);
        else if(key==='ArrowLeft'&&focusKey==='drink')step(-1);else if(key==='ArrowRight'&&focusKey==='drink')step(1);
        else if(key==='Enter')activate();
    }
    const menuKeys=new Set(['ArrowUp','ArrowDown','ArrowLeft','ArrowRight','Enter','Escape',' ']);
    function consume(event){if(!menuKeys.has(event.key)||event.isComposing)return false;event.preventDefault();event.stopImmediatePropagation();return true;}
    function keyDown(event){consume(event);}
    function keyUp(event){if(!consume(event))return;keyAction(event.key===' '?'Enter':event.key,'browser');}
    addListernEvent('clubMenuKey',(token,key)=>{if(token===session&&menuKeys.has(key))keyAction(key,'native');});
    onMount(()=>{
        window.addEventListener('keydown',keyDown,true);window.addEventListener('keyup',keyUp,true);
        return ()=>{window.removeEventListener('keydown',keyDown,true);window.removeEventListener('keyup',keyUp,true);};
    });
    onDestroy(()=>{clearTimeout(submitTimer);if(!closing)executeClient('client.club.close',session,false);});
</script>
<CompactMenu id="regal-club-menu" title={catalog.venue} label="Алкоголь" wide={true} onClose={close} onCloseFocus={()=>focus('close')} closeSelected={focusKey==='close'}>
    <div class="club-drink-grid" aria-label="Напитки">
        {#each catalog.products as item,i (item.itemId)}
            <button type="button" class="club-drink-card" data-tone={tones[item.itemId]||'clear'} class:selected={index===i} class:focused={index===i&&focusKey==='drink'} aria-pressed={index===i} aria-label={`${item.name}, ${typeFor(item.itemId)}, ${money(item.price)}`} onclick={()=>choose(i)} onfocus={()=>choose(i)}>
                <div class="club-art">
                    {#if imageFor(item.itemId)&&!missingArt.includes(item.itemId)}
                        <img src={imageFor(item.itemId)} alt={item.name} draggable="false" onerror={()=>markMissing(item.itemId)}/>
                    {:else}
                        <div class="club-art-fallback"><svg viewBox="0 0 32 64" aria-hidden="true"><path d="M12 3h8v13l4 7c3 4 4 8 4 13v22a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3V36c0-5 1-9 4-13l4-7zM12 8h8M5 34h22M5 46h22"/></svg><small>Нет изображения</small></div>
                    {/if}
                    {#if index===i}<span class="club-selected-mark" aria-hidden="true"><svg viewBox="0 0 16 16"><path d="m3.5 8 3 3 6-6"/></svg></span>{/if}
                </div>
                <div class="club-product"><strong>{item.name}</strong><small class="club-product-type">{typeFor(item.itemId)}</small><span>{money(item.price)}</span></div>
            </button>
        {/each}
    </div>
    {#if catalog.owner}
        <button type="button" class="club-row club-stock-toggle" class:focused={focusKey==='stock'} aria-expanded={stockOpen} onfocus={()=>focus('stock')} onclick={()=>{focus('stock');stockOpen=!stockOpen;}}><span>Склад</span><span class="club-muted">{stockOpen?'−':'+'}</span></button>
        {#if stockOpen}
            <div class="club-stock" aria-label="Остатки на складе"><div><span>Материалы</span><strong>{catalog.materials}</strong></div>{#each catalog.products as item}<div><span>{item.name}</span><strong>{item.stock}</strong></div>{/each}</div>
        {/if}
        <button type="button" class="club-row" class:focused={focusKey==='take'} disabled={pending} onclick={()=>submit('take')} onfocus={()=>focus('take')}>Взять со склада</button>
        <button type="button" class="club-row" class:focused={focusKey==='craft'} disabled={pending} onclick={()=>submit('craft')} onfocus={()=>focus('craft')}>Скрафтить</button>
    {/if}
    {#if catalog.canSetPrice}<button type="button" class="club-row" class:focused={focusKey==='price'} disabled={pending} onclick={()=>submit('price')} onfocus={()=>focus('price')}>Установить цену</button>{/if}
    <button type="button" class="club-buy" class:focused={focusKey==='buy'} disabled={pending} onclick={()=>submit('buy')} onfocus={()=>focus('buy')} aria-label={`Купить ${product.name}, ${money(product.price)}`}>Купить</button>
</CompactMenu>
