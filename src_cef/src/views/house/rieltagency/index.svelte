<script>
    import { executeClient } from 'api/rage'
    import './main.sass'
    import './regal.css'
    import './fonts/style.css'

    import RieltHouses from './elements/rielt-house.svelte'
    import RieltBusiness from './elements/rielt-business.svelte'
    import RieltInfoHouses from './elements/hrielt-info.svelte'
    import RieltInfoBusiness from './elements/brielt-info.svelte'

    
    export let viewData;

    if (!viewData) viewData = {
        buyPrice: 5000,
        allHouse: 0,
        houseData: [],
        allBusiness: 0,
        businessData: [],
    }


    let selectData = null;
    let houseData = [];
    let businessData = [];


    $: if (viewData.houseData && typeof viewData.houseData === "string") {
        houseData = JSON.parse (viewData.houseData)
    }

    $: if (viewData.businessData && typeof viewData.businessData === "string") {
        businessData = JSON.parse (viewData.businessData)
    }
    const Views = {
        RieltHouses,
        RieltBusiness
    }

    let SelectViews = "RieltHouses";

    const OnUpdatePage = (page) => {
        selectData = null;
        SelectViews = page;
    }

    
    const onAddHouse = (data) => {
        data = JSON.parse (data)

        if (!data || !data.length)
            return;

        houseData = [
            ...data,
            ...houseData
        ]
    }

    const onAddBusiness = (data) => {
        data = JSON.parse (data)

        if (!data || !data.length)
            return;

        businessData = [
            ...data,
            ...businessData
        ]
    }

    window.events.addEvent("cef.rieltagency.addHouse", onAddHouse);
    window.events.addEvent("cef.rieltagency.addBusiness", onAddBusiness);

    import { onDestroy } from 'svelte'
    onDestroy(() => {
        window.events.removeEvent("cef.rieltagency.addHouse", onAddHouse);
        window.events.removeEvent("cef.rieltagency.addBusiness", onAddBusiness);
    });

    const onSelectData = (data, type) => {
        selectData = data;
        selectData.typeData = type;
    }

    const handleKeyUp = (event) => {
        const { keyCode } = event;
        
        if (keyCode === 27) 
            onEsc ();
        else if (keyCode === 13 && !event.target?.closest?.("button,input,textarea,select"))
            onBuy ();
    }

    const onEsc = () => {
        
        if (selectData)
            selectData = null;
        else
            executeClient ("client.rieltagency.close");
    }

    const onBuy = () => {
        if (selectData) {
            executeClient ("client.rieltagency.buy", selectData[0], selectData.typeData == "house" ? 0 : 1);
        }
    }
</script>

<svelte:window on:keyup={handleKeyUp} />

<div id="rielt" class="regal-realty">
    <section class="regal-realty-panel">
        <header class="regal-realty-header">
            <div><small>REGAL · НЕДВИЖИМОСТЬ</small><h1>Риелторское агентство</h1><p>Доступные дома и бизнесы штата</p></div>
            <div class="regal-realty-headright"><div><strong>{houseData.length + businessData.length}</strong><small>В продаже</small></div><button type="button" class="regal-realty-close" on:click={onEsc}><kbd>ESC</kbd><span>×</span></button></div>
        </header>
        <div class="regal-realty-main">
            <aside class="regal-realty-nav">
                <h2>Категории</h2>
                <button type="button" class:active={SelectViews==="RieltHouses"} on:click={()=>OnUpdatePage("RieltHouses")}><span class="houseicon-house"></span><span><strong>Дома</strong><small>В продаже: {houseData.length} / {viewData.allHouse}</small></span></button>
                <button type="button" class:active={SelectViews==="RieltBusiness"} on:click={()=>OnUpdatePage("RieltBusiness")}><span class="regal-realty-shop-icon"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="M3 9h18l-2-5H5L3 9Zm1 0v11h16V9M8 20v-6h5v6M3 9v1a3 3 0 0 0 6 0 3 3 0 0 0 6 0 3 3 0 0 0 6 0V9"/></svg></span><span><strong>Бизнесы</strong><small>В продаже: {businessData.length} / {viewData.allBusiness}</small></span></button>
                <div class="regal-realty-note"><strong>Как это работает</strong><p>Выберите объект и получите сведения о его местоположении. Стоимость сведений указана в карточке объекта.</p></div>
            </aside>
            <main class="regal-realty-content">
                {#if selectData && selectData.typeData === "house"}
                    <RieltInfoHouses {selectData} buyPrice={viewData.buyPrice}/>
                {:else if selectData && selectData.typeData === "business"}
                    <RieltInfoBusiness {selectData} buyPrice={viewData.buyPrice}/>
                {:else if Views[SelectViews]}
                    <svelte:component this={Views[SelectViews]} {houseData} {businessData} {onSelectData}/>
                {/if}
            </main>
        </div>
        <footer class="regal-realty-footer">
            {#if selectData}
                <button type="button" class="regal-realty-back" on:click={onEsc}>Вернуться к списку</button>
                <button type="button" class="regal-realty-buy" on:click={onBuy}>Получить сведения <kbd>ENTER</kbd></button>
            {:else}
                <span>Выберите объект, чтобы открыть подробную информацию</span>
            {/if}
        </footer>
    </section>
</div>
