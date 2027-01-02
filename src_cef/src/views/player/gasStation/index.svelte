<script>
    import VehicleTitle from "components/VehicleTitle.svelte";
    import { executeClient } from 'api/rage';
    import { getVehicleArt } from 'api/vehicle-art.mjs';
    import { normalizeFuelQuote, fuelSelection, fuelStationBrand } from 'api/station-fuel-display.mjs';
    import { onDestroy } from 'svelte';
    import ltd from './assets/images/ltd.webp';
    import ron from './assets/images/ron.webp';
    import globe from './assets/images/globe_oil.webp';
    import sandys from './assets/images/sandys.webp';
    import xero from './assets/images/xero.webp';
    import './assets/css/petrol.css';

    const quote = window.stationFuelQuote;
    const valid = typeof quote==='string' && /^[a-f0-9]{32}$/i.test(quote);
    const display = valid ? normalizeFuelQuote(window.stationFuelDisplay) : null;
    const brand = fuelStationBrand(display);
    const logos = {ltd,ron,globe_oil:globe,sandys,xero};
    const art = getVehicleArt(display?.model);
    const vehicleName = art.model && art.name!==art.model
        ? art.isRL ? art.name : [art.brandName,art.name].filter(Boolean).join(' ')
        : display?.displayName || art.model || 'Неизвестная модель';
    let failedPhoto = false;
    let amount = 0;
    let submitted = false;
    $: selection = fuelSelection(display,amount);
    $: currentPercent = display ? 100*display.fuel/display.maxFuel : 0;
    $: expectedPercent = display ? 100*(selection?.after ?? display.fuel)/display.maxFuel : 0;
    $: canBuy = Boolean(valid && display && !submitted && selection && selection.amount>0);
    $: government = Boolean(valid && display?.governmentLiters>0 && !submitted);
    const currency = n => '$'+Number(n).toLocaleString('ru-RU').replace(/\u00a0/g,' ');
    const setAmount = n => {
        if (!display || !Number.isFinite(n)) return;
        amount=Math.max(0,Math.min(display.maxBuy,Math.round(n)));
    };
    const setTypedAmount = event => {
        setAmount(Number(event.currentTarget.value));
        event.currentTarget.value=String(amount);
    };
    const submit = (event,...args) => {
        if (submitted || !valid) return;
        submitted = true;
        executeClient(event,quote,...args);
    };
    const buy = () => {
        if (!canBuy) return;
        submit(amount===display.free && display.canFull ? 'petrol.full' : 'petrol',...(amount===display.free && display.canFull ? [] : [amount]));
    };
    const cancel = () => submit('closePetrol');
    const onKey = event => {
        if(event.key==='Escape'){event.preventDefault();cancel();}
    };
    const reset = () => {if(!submitted)setAmount(0);};
    window.petrol={reset};
    onDestroy(()=>{if(window.petrol?.reset===reset)delete window.petrol;});
</script>

<svelte:window on:keydown={onKey}/>
<div id="regal-fuel" class="petrol-menu">
    <section class="fuel-panel" aria-label="Заправка">
        <button class="fuel-close" aria-label="Закрыть" on:click={cancel} disabled={submitted}><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="m6 6 12 12M18 6 6 18"/></svg></button>
        {#if display}
            <div class="fuel-top">
                <div class="fuel-station">
                    {#if brand.key && logos[brand.key]}
                        <img class="fuel-logo" src={logos[brand.key]} alt={brand.name}/>
                    {:else}
                        <svg class="fuel-logo neutral" viewBox="0 0 48 48" fill="none" stroke="currentColor" stroke-width="2.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 43h24M11 43V7a3 3 0 0 1 3-3h14a3 3 0 0 1 3 3v36M11 18h20m0 9h4a4 4 0 0 1 4 4v5a3 3 0 0 0 6 0V19l-7-7v9l7 4"/></svg>
                    {/if}
                    <h2>{brand.name}</h2>
                    <div class="fuel-meta">АЗС №{display.bizId}</div>
                    {#if display.address}<div class="fuel-address"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round"><path d="M12 22S4 14 4 8a8 8 0 1 1 16 0c0 6-8 14-8 14Z"/><circle cx="12" cy="8" r="2.5"/></svg><span>{display.address}</span></div>{/if}
                </div>
                <div class="fuel-gauge">
                    <h2>Выберите топливо</h2>
                    <div class="fuel-arc" role="img" aria-label={`Топливо: ${display.fuel} из ${display.maxFuel} л`}>
                        <svg viewBox="0 0 376 196" class="fuel-arc-shape" aria-hidden="true">
                            <path d="M10 188 A178 178 0 0 1 366 188" fill="none" stroke="#303035" stroke-width="6" pathLength="100"/>
                            <path d="M10 188 A178 178 0 0 1 366 188" fill="none" stroke="#776432" stroke-width="6" pathLength="100" stroke-dasharray={`${expectedPercent} 100`}/>
                            <path d="M10 188 A178 178 0 0 1 366 188" fill="none" stroke="#efc84b" stroke-width="6" pathLength="100" stroke-dasharray={`${currentPercent} 100`}/>
                        </svg>
                        {#if art.photo && !failedPhoto}<img class="fuel-car" src={art.photo} alt={vehicleName} on:error={()=>failedPhoto=true}/>{/if}
                        <span class="fuel-empty">E</span><span class="fuel-full">F</span>
                    </div>
                </div>
                <div class="fuel-vehicle"><div class="fuel-meta">Автомобиль</div><h2><VehicleTitle name={vehicleName} isRL={art.isRL}/></h2></div>
            </div>
            <div class="fuel-controls">
                <div class="fuel-choose">
                    <h3>Количество топлива</h3>
                    <div class="fuel-input-row">
                        <div class="fuel-number">
                            <button aria-label="Уменьшить" on:click={()=>setAmount(amount-1)} disabled={submitted||amount<=0}>−</button>
                            <label><input aria-label="Количество литров" type="number" min="0" max={display.maxBuy} step="1" value={amount} on:input={setTypedAmount} disabled={submitted}/><span>л</span></label>
                            <button aria-label="Увеличить" on:click={()=>setAmount(amount+1)} disabled={submitted||amount>=display.maxBuy}>+</button>
                        </div>
                        <div class="fuel-range-wrap">
                            <input type="range" min="0" max={display.maxBuy} step="1" aria-label="Объём заправки" value={amount} style={`--fuel-progress:${display.maxBuy ? 100*amount/display.maxBuy : 0}%`} on:input={e=>setAmount(Number(e.currentTarget.value))} disabled={submitted||display.maxBuy===0}/>
                            <div class="fuel-scale"><span>0 л</span><span>{display.maxBuy} л</span></div>
                        </div>
                    </div>
                    <div class="fuel-presets">
                        <button disabled={submitted||display.maxBuy<10} on:click={()=>setAmount(10)}>10 л</button>
                        <button disabled={submitted||display.maxBuy<20} on:click={()=>setAmount(20)}>20 л</button>
                        <button disabled={submitted||!display.canFull} on:click={()=>setAmount(display.free)}>Полный бак</button>
                    </div>
                </div>
                <div class="fuel-pay">
                    <div class="fuel-meta">К оплате</div>
                    <strong class="fuel-total">{currency(selection?.total||0)}</strong>
                    <div class="fuel-meta">Наличными</div>
                    <button class="fuel-buy" on:click={buy} disabled={!canBuy}>{submitted?'Запрос обрабатывается…':'Заправить'}</button>
                    {#if display.governmentLiters>0}<button class="fuel-government" disabled={!government} on:click={()=>submit('petrol.gov')}>За счёт организации · {display.governmentLiters} л</button>{/if}
                </div>
            </div>
        {:else}
            <div class="fuel-unavailable">Предложение АЗС недоступно. Откройте меню заново.</div>
        {/if}
    </section>
</div>
