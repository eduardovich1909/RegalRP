<script>
    import { businessType } from 'json/realEstate.js'
    import { realtyMoney } from '../money.js'
    import RealtyIcon from './RealtyIcon.svelte'
    export let selectData;
    export let buyPrice;
</script>
<div class="regal-realty-detail">
    <header class="regal-realty-hero">
        <span class="regal-realty-hero-art"><RealtyIcon type="business"/></span>
        <div>
            <h2>Бизнес №{selectData[0]}</h2>
            <p class="regal-realty-class">{businessType[selectData[1]]}</p>
            <strong class="regal-realty-price">{realtyMoney(selectData[2])}</strong>
            <p class="regal-realty-price-label">Государственная цена</p>
        </div>
    </header>
    <dl class="regal-realty-business-stats"><div><dt>Тип бизнеса</dt><dd>{businessType[selectData[1]]}</dd></div><div><dt>Налоги</dt><dd>{realtyMoney(selectData[3])}</dd></div></dl>
    <div class="regal-realty-fee"><div><strong>Стоимость сведений</strong><p>Оплата информации о местоположении, а не покупка бизнеса.</p></div><strong>{realtyMoney(buyPrice)}</strong></div>
</div>
