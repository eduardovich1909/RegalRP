<script>
    import VehicleTitle from "components/VehicleTitle.svelte";
    import { executeClient } from 'api/rage';
    import { charMoney } from 'store/chars';
    import { getVehicleArt } from 'api/vehicle-art.mjs';
    import { onDestroy } from 'svelte';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './main.sass';
    import './fonts/style.css';
    import Color from './color.svelte';

    const groups=[
        {key:'performance',title:'Характеристики',icon:'Engine',parts:['Engine','Turbo','Transmission','Suspension','Brakes']},
        {key:'body',title:'Кузов',icon:'FrontBumper',parts:['Spoiler','FrontBumper','RearBumper','SideSkirt','Muffler','Frame','Lattice','Hood','Wings','Roof']},
        {key:'appearance',title:'Внешний вид',icon:'FrontWheels',parts:['FrontWheels','WindowTint','Color1','Color2','ColorAdditional','Cover','Vinyls','NumberPlate']},
        {key:'lights',title:'Свет и звук',icon:'Headlights',parts:['Xenon','Headlights','Horn']}
    ];
    const parse=value=>{try {const result=typeof value==='string'?JSON.parse(value):value;return Array.isArray(result)?result:[];}catch{return [];}};
    const money=value=>Number.isSafeInteger(value)&&value>=0?'$ '+String(value).replace(/\B(?=(\d{3})+(?!\d))/g,' '):'—';
    const camera=enabled=>executeClient('client.camera.toggled',enabled);
    let category=[],submenu=[],activeGroup=null,activePart=null,activeSub=null,lists=[],selectedId=null;
    let color=false,colorListsId=0,pending=false,model='',failedLogo=false;
    let values=[null,null,null,null],maxima=[null,null,null,null];
    const specNames=['Скорость','Торможение','Ускорение','Сцепление'];
    const specOrder=[0,2,1,3];
    let partsBar;
    $: availableGroups=groups.filter(g=>category.some(c=>g.parts.includes(c.category)));
    $: group=groups.find(g=>g.key===activeGroup);
    $: parts=submenu.length?submenu:(group?.parts||[]).map(key=>category.find(c=>c.category===key)).filter(Boolean);
    $: selectedPart=category.find(c=>c.category===activePart)||null;
    $: selected=lists.find(row=>row.index===selectedId)||null;
    $: art=getVehicleArt(model);
    const clearOptions=()=>{lists=[];selectedId=null;color=false;colorListsId=0;};
    const receiveCategories=raw=>{
        const entries=parse(raw).filter(c=>c&&typeof c.title==='string'&&(typeof c.category==='string'||Number.isInteger(c.category)));
        const nested=entries.some(c=>c.category==='back'||typeof c.category==='number');
        clearOptions();
        activeSub=null;
        if(nested){submenu=entries;return;}
        submenu=[];
        category=entries;
        activePart=null;
        const valid=groups.filter(g=>category.some(c=>g.parts.includes(c.category)));
        if(!valid.some(g=>g.key===activeGroup))activeGroup=valid[0]?.key??null;
    };
    const receiveLists=raw=>{
        const seen=new Set();
        lists=parse(raw).filter(row=>{
            if(!row||!Number.isInteger(row.index)||typeof row.name!=='string'||!Number.isSafeInteger(row.price)||row.price<=0||seen.has(row.index))return false;
            seen.add(row.index);return true;
        });
        selectedId=null;
    };
    const receiveColor=(enabled,type)=>{color=enabled===true&&[0,1,2].includes(type);colorListsId=color?type:0;};
    const readStats=(...stats)=>stats.slice(0,4).map(n=>Number.isFinite(n)&&n>=0?n:null);
    const progress=(value,max)=>value===null||max===null||!Number.isFinite(value)||!Number.isFinite(max)||max<=0?null:Math.max(0,Math.min(100,value/max*100));
    const handlers={
        'cef.custom.categories':receiveCategories,
        'cef.custom.lists':receiveLists,
        'cef.custom.color':receiveColor,
        'cef.custom.vehicleMaxStats':(...stats)=>maxima=readStats(...stats),
        'cef.custom.vehicleStats':(...stats)=>values=readStats(...stats),
        'cef.custom.model':value=>{model=typeof value==='string'?value:'';failedLogo=false;},
        'cef.custom.purchasePending':value=>{pending=value===true;}
    };
    for(const [name,handler] of Object.entries(handlers))window.events.addEvent(name,handler);
    onDestroy(()=>{for(const name of Object.keys(handlers))window.events.removeEvent(name);camera(true);});
    const chooseGroup=key=>{
        if(pending||key===activeGroup||!availableGroups.some(g=>g.key===key))return;
        activeGroup=key;
        if(activePart!==null||submenu.length){
            clearOptions();activePart=null;activeSub=null;submenu=[];
            executeClient('client.custom.category','back');
        }
        if(partsBar)partsBar.scrollLeft=0;
    };
    const choosePart=row=>{
        if(pending||!parts.includes(row))return;
        if(submenu.length){
            if(row.category===activeSub)return;
            clearOptions();activeSub=row.category;
        }else{
            if(row.category===activePart)return;
            clearOptions();activePart=row.category;
        }
        executeClient('client.custom.category',row.category);
    };
    const pick=row=>{
        if(pending||!lists.includes(row)||row.index===selectedId)return;
        selectedId=row.index;
        executeClient('client.custom.item',row.index);
    };
    const buy=()=>{if(!pending&&selected&&activePart!==null)executeClient('client.custom.buy');};
    const close=()=>{if(!pending)executeClient('client.custom.exit');};
    const wheel=e=>{if(partsBar&&partsBar.scrollWidth>partsBar.clientWidth){partsBar.scrollLeft+=e.deltaY||e.deltaX;e.preventDefault();}};
    const partIcon=row=>typeof row.category==='number'||row.category==='back'?activePart:row.category;
    const label=row=>row.category==='Transmission'?'КПП':row.title;
</script>
<div id="lscustoms">
    <div class="tuning-logo" aria-label="Los Santos Customs"></div>
    {#if art.model}
        <div class="tuning-model">
            {#if art.logo&&!failedLogo}<img src={art.logo} alt="" on:error={()=>failedLogo=true}/>{/if}
            <div>{#if art.brandName}<small>{art.brandName}</small>{/if}<strong><VehicleTitle name={art.name} isRL={art.isRL}/></strong></div>
        </div>
    {/if}
    <header class="tuning-header" on:mouseenter={()=>camera(false)} on:mouseleave={()=>camera(true)}>
        <button type="button" class="tuning-exit" disabled={pending} on:click={close}><kbd>ESC</kbd>Выйти</button>
        <span>Баланс</span><strong>{money($charMoney)}</strong>
    </header>
    <aside class="tuning-groups" aria-label="Категории" on:mouseenter={()=>camera(false)} on:mouseleave={()=>camera(true)}>
        {#each availableGroups as g (g.key)}
            <button type="button" class:active={g.key===activeGroup} aria-pressed={g.key===activeGroup} disabled={pending} on:click={()=>chooseGroup(g.key)}>
                <i class={'ilsc-'+g.icon}></i><span>{g.title}</span><b>›</b>
            </button>
        {:else}
            <p>Нет доступных категорий</p>
        {/each}
    </aside>
    <nav class="tuning-parts" aria-label="Детали" bind:this={partsBar} on:wheel|nonpassive={wheel} on:mouseenter={()=>camera(false)} on:mouseleave={()=>camera(true)}>
        {#each parts as row (row.category)}
            <button type="button" title={row.title} class:active={submenu.length?row.category===activeSub:row.category===activePart} aria-pressed={submenu.length?row.category===activeSub:row.category===activePart} disabled={pending} on:click={()=>choosePart(row)}>
                {#if row.category==='back'}<span>‹</span>{:else}<i class={'ilsc-'+partIcon(row)}></i>{/if}<span>{label(row)}</span>
            </button>
        {/each}
    </nav>
    <aside class="tuning-details" aria-label="Детали и характеристики" on:mouseenter={()=>camera(false)} on:mouseleave={()=>camera(true)}>
        {#if selectedPart}
            <h2>{selectedPart.title}</h2>
            <div class="tuning-options">
                {#each lists as row (row.index)}
                    <button type="button" class:active={row.index===selectedId} aria-pressed={row.index===selectedId} disabled={pending} on:click={()=>pick(row)}><span>{row.name}</span><b>{money(row.price)}</b></button>
                {:else}
                    {#if !submenu.length}<p>Нет доступных вариантов</p>{/if}
                {/each}
                {#if color}
                    <div class="tuning-color" inert={pending}>
                        {#key colorListsId}<Color title={selectedPart.title} lists={colorListsId}/>{/key}
                    </div>
                {/if}
            </div>
        {/if}
        <section class="tuning-statistics">
            <h3>Характеристики</h3>
            {#each specOrder as i}
                <div class="tuning-stat"><span>{specNames[i]}</span>
                    {#if progress(values[i],maxima[i])!==null}
                        <div class="track"><div style:width={progress(values[i],maxima[i])+'%'}></div></div>
                    {:else}<span class="unknown">—</span>{/if}
                </div>
            {/each}
        </section>
    </aside>
    {#if selectedPart}
        <div class="tuning-purchase" on:mouseenter={()=>camera(false)} on:mouseleave={()=>camera(true)}>
            <div><span>Стоимость</span><strong>{selected?money(selected.price):'—'}</strong></div>
            <button type="button" class="tuning-install" disabled={pending||!selected} on:click={buy}>Установить</button>
        </div>
    {/if}
    <div class="tuning-camera"><svg width="20" height="28" viewBox="0 0 20 28" aria-hidden="true"><rect x="2" y="2" width="16" height="24" rx="7" stroke="currentColor" fill="none" stroke-width="1.5"/><path d="M10 2v9" stroke="currentColor" stroke-width="1.5"/></svg>Вращение камеры</div>
</div>
