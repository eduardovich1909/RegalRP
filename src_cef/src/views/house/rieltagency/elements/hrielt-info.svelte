<script>
    import { houseType } from 'json/realEstate.js'
    import { format } from 'api/formatter'
    export let selectData;
    export let buyPrice;
</script>
<div class="regal-realty-detail">
    <header><span class="houseicon-house"></span><div><small>Объект №{selectData[0]}</small><h2>Дом · {houseType[selectData[1]]}</h2><p>В продаже</p></div></header>
    <dl><div><dt>Класс недвижимости</dt><dd>{houseType[selectData[1]]}</dd></div><div><dt>Налоги</dt><dd>{selectData[3]}</dd></div><div><dt>Гаражных мест</dt><dd>{selectData[4]}</dd></div><div><dt>Государственная цена</dt><dd>${format("money",selectData[2])}</dd></div></dl>
    <div class="regal-realty-fee"><div><strong>Стоимость сведений</strong><p>Оплата информации о местоположении, а не покупка дома.</p></div><strong>${format("money",(selectData[1]+1)*buyPrice)}</strong></div>
</div>
