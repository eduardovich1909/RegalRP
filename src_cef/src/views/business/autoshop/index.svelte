<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import VehicleTitle from "components/VehicleTitle.svelte";
    import { executeClient } from 'api/rage';
    import { showroomRows, orderShowroomRows } from 'api/showroom-display.mjs';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './css/main.sass';
    import { onDestroy } from 'svelte';
    const colors=["#000","#e1e1e1","#e60000","#ff7300","#f0f000","#00e600","#00cdff","#0000e6","#be3ca5"];
    const colorNames=["Чёрный","Белый","Красный","Оранжевый","Жёлтый","Зелёный","Голубой","Синий","Фиолетовый"];
    const sort=value=>{sortKey=value;};
    let rows=[], selectedIndex=null, colorId=0, sortKey='', title='Автосалон', donate=false, ready=false, sent=false, initialized=false, selectionPending=false, selectionRequest=0;
    let failedPhotos={}, failedLogos={};
    $: list=orderShowroomRows(rows,sortKey);
    $: selected=rows.find(row=>row.index===selectedIndex)||null;
    const digits=value=>String(value).replace(/\B(?=(\d{3})+(?!\d))/g,' ');
    const monetary=(value,rb=donate)=>value==null?'—':rb?digits(value)+' RC':'$'+digits(value);
    const metric=(value,unit='')=>value==null?'—':String(value).replace('.',',')+unit;
    const camera=(enabled)=>executeClient('client.camera.toggled',enabled);
    const bridge={
        data(value,isDonate=false,name='Автосалон') {
            try {
                rows=showroomRows(typeof value==='string'?JSON.parse(value):value);
                selectedIndex=rows[0]?.index??null;
                title=typeof name==='string'&&name.trim()?name:'Автосалон';
                donate=isDonate===true;sortKey='';colorId=0;ready=false;sent=false;initialized=false;selectionPending=false;selectionRequest=0;failedPhotos={};failedLogos={};
            } catch {rows=[];selectedIndex=null;ready=false;sent=false;initialized=false;selectionPending=false;selectionRequest=0;}
        },
        ready(index,enabled,request=0) {
            if(sent||request!==selectionRequest||!rows.some(row=>row.index===index))return;
            selectedIndex=index;
            selectionPending=false;
            ready=enabled===true;
            if(ready)initialized=true;
        }
    };
    window.authShop=bridge;
    onDestroy(()=>{if(window.authShop===bridge)delete window.authShop;});
    const choose=(row)=>{
        if(sent||!initialized||((ready||selectionPending)&&selectedIndex===row.index))return;
        // Navigation stays interactive while streaming. Only the matching native
        // response may re-enable purchase, paint or test drive.
        if(selectionRequest>=2147483647)return;
        selectedIndex=row.index;ready=false;selectionPending=true;
        executeClient('auto','model',row.index,++selectionRequest);
    };
    const chooseColor=(index)=>{
        if(sent||!ready||index===colorId)return;
        colorId=index;executeClient('auto','color',index);
    };
    const close=()=>{if(sent)return;sent=true;executeClient('closeAuto');};
    const testDrive=(type)=>{if(sent||!ready||!selected)return;sent=true;executeClient('testDrive',type);};
    const buy=(type)=>{
        if(sent||!ready||!selected||(type===1?selected.personalPrice:selected.familyPrice)==null)return;
        sent=true;executeClient('buyAuto',type);
    };
    const keyboard=(event)=>{if(event.key==='Escape'||event.keyCode===27){event.preventDefault();close();}};
</script>

<svelte:window onkeyup={keyboard}/>
<div id="autoshop">
    <header class="showroom-header">
        <div><h1>{title}</h1>{#if title!=='Автосалон'}<p>Автосалон</p>{/if}</div>
        <button type="button" class="exit" onmouseenter={()=>camera(false)} onmouseleave={()=>camera(true)} onclick={close} data-keyboard-control><kbd>ESC</kbd>Выйти</button>
    </header>
    <aside class="catalog panel" aria-label="Каталог автомобилей" onmouseenter={()=>camera(false)} onmouseleave={()=>camera(true)}>
        <h2>Автомобили</h2>
        <div class="sort-label">Сортировка</div>
        <div class="sort">
            <button type="button" class:active={sortKey==="price"} aria-pressed={sortKey==="price"} data-keyboard-control onclick={() => sort ("price")}>Цена</button>
            <button type="button" class:active={sortKey==="speed"} aria-pressed={sortKey==="speed"} data-keyboard-control onclick={() => sort ("speed")}>Скорость</button>
            <button type="button" class:active={sortKey==="seat"} aria-pressed={sortKey==="seat"} data-keyboard-control onclick={() => sort ("seat")}>Места</button>
            <button type="button" class:active={sortKey==="boost"} aria-pressed={sortKey==="boost"} data-keyboard-control onclick={() => sort ("boost")}>Разгон</button>
        </div>
        <div class="catalog-list">
            {#each list as row (row.index)}
                <button type="button" class="vehicle" class:active={selectedIndex===row.index} aria-pressed={selectedIndex===row.index} disabled={sent||!initialized} onclick={()=>choose(row)} data-keyboard-control>
                    <div class="thumb">
                        {#if row.art.photo&&!failedPhotos[row.index]}
                            <img src={row.art.photo} alt="" onerror={()=>failedPhotos={...failedPhotos,[row.index]:true}}/>
                        {:else}
                            <svg viewBox="0 0 64 36" aria-hidden="true"><path d="M7 25V16l7-3 7-8h23l9 8 6 3v9h-5m-8 0H19m-8 0H7M21 5l-7 11h39L44 5" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linejoin="round"/><circle cx="15" cy="25" r="5" fill="none" stroke="currentColor" stroke-width="2.4"/><circle cx="50" cy="25" r="5" fill="none" stroke="currentColor" stroke-width="2.4"/></svg>
                        {/if}
                    </div>
                    <div class="vehicle-text">
                        {#if row.art.brandName}<small>{row.art.brandName}</small>{/if}
                        <strong><VehicleTitle name={row.art.name} isRL={row.art.isRL}/></strong><span>{monetary(row.price)}</span>
                    </div>
                </button>
            {:else}
                <p class="empty">Нет доступных автомобилей</p>
            {/each}
        </div>
    </aside>
    {#if selected}
        <!-- The native camera renders the real vehicle between the two panels. -->
        <div class="model-heading" aria-hidden="true">
            {#if selected.art.logo&&!failedLogos[selected.index]}
                <img src={selected.art.logo} alt="" onerror={()=>failedLogos={...failedLogos,[selected.index]:true}}/>
            {:else if selected.art.brandName}<span>{selected.art.brandName}</span>{/if}
            <h2><VehicleTitle name={selected.art.name} isRL={selected.art.isRL}/></h2>
        </div>
        <aside class="details panel" aria-label="Характеристики и покупка" onmouseenter={()=>camera(false)} onmouseleave={()=>camera(true)}>
            <h2>Характеристики</h2>
            <div class="specs">
                <div><span>Макс. скорость</span><strong>{metric(selected.speed,' км/ч')}</strong></div>
                <div><span>Разгон</span><strong>{metric(selected.boost)}</strong></div>
                <div><span>Количество мест</span><strong>{metric(selected.seat)}</strong></div>
                <div><span>Багажник</span><strong>{metric(selected.invslots,' слотов')}</strong></div>
                <div><span>Гос. стоимость</span><strong>{monetary(selected.gosPrice,false)}</strong></div>
            </div>
            <section class="color-section">
                <h3>Цвет автомобиля</h3>
                <div class="colors">
                    {#each colors as color,index}
                        <button type="button" class="swatch" class:active={colorId===index} style:background={color} aria-label={colorNames[index]} aria-pressed={colorId === index} disabled={!ready||sent} onclick={()=>chooseColor(index)} data-keyboard-control></button>
                    {/each}
                </div>
            </section>
            <section class="drive">
                <h3>Тест-драйв</h3>
                <div>
                    <button type="button" disabled={!ready||sent} onclick={()=>testDrive(1)} data-keyboard-control>Обычный · $100</button>
                    <button type="button" disabled={!ready||sent} onclick={()=>testDrive(2)} data-keyboard-control>FT · $300</button>
                </div>
            </section>
            <section class="purchase">
                <span>Стоимость</span>
                <strong>{#if donate&&(selected.personalPrice??selected.price)!=null}<CurrencyIcon size="1em"/>{/if}{monetary(selected.personalPrice??selected.price)}</strong>
                {#if selected.personalPrice!==null}<button type="button" class="buy" disabled={!ready||sent} onclick={()=>buy(1)} data-keyboard-control>Купить</button>{/if}
                {#if selected.familyPrice!==null}<button type="button" class="family" disabled={!ready||sent} onclick={()=>buy(2)} data-keyboard-control><span>Купить для семьи</span><b>{#if donate&&selected.familyPrice!=null}<CurrencyIcon size="1em"/>{/if}{monetary(selected.familyPrice)}</b></button>{/if}
            </section>
        </aside>
        <div class="inspect"><kbd>ЛКМ</kbd>Осмотреть</div>
    {/if}
</div>
