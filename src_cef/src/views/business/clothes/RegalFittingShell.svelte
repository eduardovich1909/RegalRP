<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import { charMoney } from 'store/chars';
    import { accountRedbucks } from 'store/account';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import '@/views/player/menu/fonts/items/style.css';
    import './fonts/style.css';
    import './regal-fitting.sass';
    let {kind,title,categoryNames,menuData=[],selectMenu={},dictionaryData=[],selectDictionary=false,priceType=0,isLoad=false,purchaseReady=false,validChoice=true,
        chooseMenu,chooseItem,getName,onBuy,onExit,camera,action='Купить',refCategory=$bindable(),children}=$props();
    const fmt=n=>String(n).replace(/\B(?=(\d{3})+(?!\d))/g,' ');
    const money=n=>Number.isSafeInteger(n)&&n>=0?(priceType===1?fmt(n)+' RC':'$ '+fmt(n)):'—';
    const value=row=>priceType===1?row?.Donate:row?.Price;
    const price=row=>Number.isSafeInteger(value(row))&&value(row)>0?money(value(row)):'—';
    const categoryName=row=>categoryNames[row?.dictionary]||row?.title||'';
    const displayName=row=>{
        const raw=getName(row.descName??row.Name??row.Id);
        if(raw===undefined||raw===null)return '#'+row.Id;
        return String(raw).replace(/&(?:amp|lt|gt|quot|#39|#039|apos);/g,m=>({'&amp;':'&','&lt;':'<','&gt;':'>','&quot;':'"','&#39;':"'",'&#039;':"'",'&apos;':"'"})[m]||m)
            .replace(/\[\d+\]$/,'').trim()||'#'+row.Id;
    };
    let allowed=$derived(!isLoad&&purchaseReady&&validChoice&&!!selectDictionary&&dictionaryData.includes(selectDictionary)&&Number.isSafeInteger(value(selectDictionary))&&value(selectDictionary)>0);
</script>
<div id={'regal-'+kind} class={["regal-fitting",kind]}>
    <h1>{title}</h1>
    <header role="group" aria-label="Баланс и выход" class="fit-header" onmouseenter={()=>camera(false)} onmouseleave={()=>camera(true)}>
        <button class="fit-exit" type="button" onclick={onExit}><kbd>ESC</kbd>Выйти</button>
        <span>Баланс</span><strong>{#if priceType===1&&Number.isSafeInteger($accountRedbucks)&&$accountRedbucks>=0}<CurrencyIcon size="1em"/>{/if}{money(priceType===1?$accountRedbucks:$charMoney)}</strong>
    </header>
    <aside class="fit-categories" aria-label="Категории" onmouseenter={()=>camera(false)} onmouseleave={()=>camera(true)}>
        {#each menuData as cat (cat.dictionary)}
            <button type="button" class={selectMenu===cat?"active":""} aria-pressed={selectMenu===cat} disabled={isLoad} onclick={()=>chooseMenu(cat)}>
                <i class={cat.icon}></i><span>{categoryName(cat)}</span><b>›</b>
            </button>
        {:else}<p>Нет доступных категорий</p>{/each}
    </aside>
    <aside class="fit-details" aria-label="Каталог" onmouseenter={()=>camera(false)} onmouseleave={()=>camera(true)}>
        {#if selectMenu.dictionary}<h2>{categoryName(selectMenu)}</h2>{/if}
        <div class="fit-options" bind:this={refCategory}>
            {#each dictionaryData as row,index (row.Id)}
                <button type="button" id={'menu_'+index} class={row===selectDictionary?"active":""} aria-pressed={row===selectDictionary} disabled={isLoad} onclick={()=>chooseItem(row)}>
                    <span>{displayName(row)}</span><b>{price(row)}</b>
                </button>
            {:else}<p>{isLoad?'Загрузка…':'Нет доступных вариантов'}</p>{/each}
        </div>
        {@render children?.()}
    </aside>
    <footer class="fit-purchase" onmouseenter={()=>camera(false)} onmouseleave={()=>camera(true)}>
        <div><span>Стоимость</span><strong>{#if priceType===1&&selectDictionary&&Number.isSafeInteger(value(selectDictionary))&&value(selectDictionary)>0}<CurrencyIcon size="1em"/>{/if}{selectDictionary?price(selectDictionary):'—'}</strong></div>
        <button class="fit-buy" type="button" disabled={!allowed} onclick={onBuy}>{action}</button>
    </footer>
    <div class="fit-camera"><svg width="20" height="28" viewBox="0 0 20 28" aria-hidden="true"><rect x="2" y="2" width="16" height="24" rx="7" stroke="currentColor" fill="none" stroke-width="1.5"/><path d="M10 2v9" stroke="currentColor" stroke-width="1.5"/></svg>Вращение камеры</div>
</div>
