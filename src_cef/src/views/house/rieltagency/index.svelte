<script>
    import { executeClient } from 'api/rage'
    import './regal.css'
    import '@/views/assets/fonts/regal-inter/font.sass'
    import RealtyIcon from './elements/RealtyIcon.svelte'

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


    let SelectViews = "RieltHouses";
    let sortType = [0];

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
        selectData = Object.assign([...data], {typeData: type});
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
    <section class={selectData ? "regal-realty-panel detail-view" : "regal-realty-panel"}>
        <header class="regal-realty-header">
            <h1>Риелторское агентство</h1>
            <button type="button" class="regal-realty-close" aria-label="ESC" on:click={onEsc}>ESC</button>
        </header>
        <div class="regal-realty-main">
            <nav class="regal-realty-nav" aria-label="Тип недвижимости">
                <button type="button" class:active={SelectViews==="RieltHouses"} aria-pressed={SelectViews==="RieltHouses"} on:click={()=>OnUpdatePage("RieltHouses")}><span class="regal-realty-nav-icon"><RealtyIcon/></span><strong>Дома</strong></button>
                <button type="button" class:active={SelectViews==="RieltBusiness"} aria-pressed={SelectViews==="RieltBusiness"} on:click={()=>OnUpdatePage("RieltBusiness")}><span class="regal-realty-nav-icon"><RealtyIcon type="business"/></span><strong>Бизнесы</strong></button>
            </nav>
            <main class="regal-realty-content">
                {#if selectData}
                    <button type="button" class="regal-realty-breadcrumb" on:click={onEsc}><span aria-hidden="true">‹</span> {selectData.typeData === "house" ? "Дома" : "Бизнесы"}</button>
                    {#if selectData.typeData === "house"}
                        <RieltInfoHouses {selectData} buyPrice={viewData.buyPrice}/>
                    {:else if selectData.typeData === "business"}
                        <RieltInfoBusiness {selectData} buyPrice={viewData.buyPrice}/>
                    {/if}
                    <footer class="regal-realty-footer">
                        <button type="button" class="regal-realty-back" on:click={onEsc}>Вернуться к списку</button>
                        <button type="button" class="regal-realty-buy" on:click={onBuy}>Получить сведения</button>
                    </footer>
                {:else if SelectViews === "RieltHouses"}
                    <RieltHouses {houseData} {onSelectData} {sortType} onSortTypeChange={value=>sortType=value} />
                {:else}
                    <RieltBusiness {businessData} {onSelectData}/>
                {/if}
            </main>
        </div>
    </section>
</div>
