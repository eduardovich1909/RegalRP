<script>
    import { businessType } from 'json/realEstate.js'
    import { format } from 'api/formatter'
    export let selectData;
    export let buyPrice;
</script>
<div class="regal-realty-detail">
    <header><span class="regal-realty-shop-icon"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="M3 9h18l-2-5H5L3 9Zm1 0v11h16V9M8 20v-6h5v6M3 9v1a3 3 0 0 0 6 0 3 3 0 0 0 6 0 3 3 0 0 0 6 0V9"/></svg></span><div><small>Объект №{selectData[0]}</small><h2>{businessType[selectData[1]]}</h2><p>В продаже</p></div></header>
    <dl><div><dt>Тип бизнеса</dt><dd>{businessType[selectData[1]]}</dd></div><div><dt>Налоги</dt><dd>{selectData[3]}</dd></div><div><dt>Государственная цена</dt><dd>${format("money",selectData[2])}</dd></div></dl>
    <div class="regal-realty-fee"><div><strong>Стоимость сведений</strong><p>Оплата информации о местоположении, а не покупка бизнеса.</p></div><strong>${format("money",buyPrice)}</strong></div>
</div>
