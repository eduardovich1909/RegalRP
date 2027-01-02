<script>
    import { format } from 'api/formatter';
    import {propertyBridge} from "api/property-rage";
    const {executeClientToGroup}=propertyBridge();
    import { buttonKeyDown,buttonKeyUp } from 'api/keyboard-access.mjs';
    import heal from '../../../assets/images/heal.png';
    import signal from '../../../assets/images/signal.png';
    export let snapshot;
    export let onSelectedViewHouse;
    export let selectedId;
    const upgrades=[
        {action:1,name:'Домашняя аптечка',desc:'Пополняет аптечки в доме.',image:heal,price:2500,flag:'Healkit'},
        {action:2,name:'Сигнализация',desc:'При взломе уведомляет ближайших полицейских.',image:signal,price:3000,flag:'Alarm'}
    ];
    function buy(upgrade){
        if(snapshot.houseData[upgrade.flag]||!snapshot.upgradeActions.includes(upgrade.action))return;
        if(!window.loaderData.delay('house.upgrade.buy',1.5))return;
        executeClientToGroup('house.fBuy',upgrade.name);
    }
</script>
<button type="button" class="rh-back" data-keyboard-control onclick={()=>onSelectedViewHouse('Menu')} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}><span>‹</span> Дом №{selectedId}</button>
<h2 class="rh-title">Улучшения дома</h2>
{#each upgrades as upgrade (upgrade.action)}
    <div class="rh-upgrade-card">
        <div class="rh-upgrade-info"><span class="rh-upgrade-art"><img src={upgrade.image} alt=""/></span><div><strong>{upgrade.name}</strong><small>{upgrade.desc}</small></div></div>
        <div class="rh-upgrade-price"><strong>$ {format('money',upgrade.price)}</strong>
            <button type="button" data-keyboard-control disabled={!!snapshot.houseData[upgrade.flag]||!snapshot.upgradeActions.includes(upgrade.action)} onclick={()=>buy(upgrade)} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>{snapshot.houseData[upgrade.flag]?'Куплено':snapshot.upgradeActions.includes(upgrade.action)?'Купить':'Недоступно'}</button>
        </div>
    </div>
{/each}
