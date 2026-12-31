<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { TimeFormat } from 'api/moment';
    import { format } from 'api/formatter';
    import { executeClient, executeClientToGroup } from 'api/rage';
    import { getVehicleArt } from 'api/vehicle-art.mjs';
    import { statusLabel, categoryLabels, isRealLifeVehicle } from './data';
    export let selectedCar;
    export let inGarage=false;
    export let onBack;
    let photoFailed=false;
    $: canDeliver=selectedCar?.category==='personal'&&!selectedCar.isRent&&['road','stored','occupied'].includes(selectedCar.status)&&selectedCar.canDeliver!==false;
    $: art=getVehicleArt(selectedCar.model);
    $: if(selectedCar)photoFailed=false;
    // Original economic and recovery actions/parameters. The server still
    // owns all pricing, authorization, settlement and the native operation.
    const actions=[
        {name:'Восстановить',func:'repair',garage:true,park:true},
        {name:'Получить дубликат ключа',func:'key'},
        {name:'Сменить замки',func:'changekey',garage:true,sell:true,park:true},
        {name:'Эвакуировать в гараж',func:'evac',garage:true,isCarGarage:false,park:true},
        {name:'Продать за $',func:'sell',sell:true}
    ];
    function visible(action,car,nearGarage){
        if (!car || car.category!=='personal' || car.status==='pending') return false;
        if (action.sell && !(typeof car.sell==='number' && car.sell>0)) return false;
        if (!car.isCreate && action.func!=='sell')return false;
        if (car.ticket) return false;
        if (action.func==='evac' && car.status!=='road') return false;
        if (action.func==='repair' && car.status==='occupied') return false;
        if (!car.isAir) {
            if (action.garage && !nearGarage)return false;
            if (action.isCarGarage!==undefined && action.isCarGarage!==car.isCarGarage)return false;
            if (action.park && car.place===-1)return false;
        }
        return true;
    }
    function allowAction(){return !!window.loaderData?.delay('onVehicleAction',1);}
    function personal(action){
        if(!visible(action,selectedCar,inGarage)||!allowAction())return;
        executeClient('client.vehicle.action',selectedCar.number,action.func);
        if(action.func==='sell')executeClientToGroup('close');
    }
    function rent(func){if(!allowAction())return;executeClient('client.rentcar.func',func);executeClientToGroup('close');}
    function deliver(){
        if(!canDeliver||!allowAction())return;
        executeClient('client.vehicle.action',selectedCar.number,'deliver');
        executeClientToGroup('close');
    }
    function locate(){
        if(!selectedCar.canLocate)return;
        if(selectedCar.isRent){rent('gpstrack');return;}
        if(!allowAction())return;
        if(selectedCar.category==='family')executeClientToGroup('cars.familyGps',selectedCar.organizationId,selectedCar.number);
        else executeClient('client.vehicle.action',selectedCar.number,'gps');
        executeClientToGroup('close');
    }
</script>
<div class="ap-details">
    <button type="button" class="ap-back" aria-label="Назад к списку" onclick={onBack}>‹ Все машины</button>
    <div class="ap-detail-scroll">
        <div class="ap-eyebrow">{categoryLabels[selectedCar.category]||selectedCar.header}</div>
        <h2>{art.name}{#if isRealLifeVehicle(selectedCar.model)} <span class="ap-rl">RL</span>{/if}</h2>
        <div class="ap-detail-picture">{#if art.photo&&!photoFailed}<img class="ap-photo" src={art.photo} alt={art.name} onerror={()=>photoFailed=true}/>{:else}<span>Нет изображения</span>{/if}</div>
        <div class="ap-data-line"><span>Госномер</span><strong class="ap-plate">{selectedCar.number}</strong></div>
        <div class="ap-data-line"><span>Пробег</span><strong title="Общий пробег пока не хранится на сервере">—</strong></div>
        <div class="ap-data-line"><span>Топливо</span><strong title="Тип топлива не определён для модели">—</strong></div>
        <div class="ap-data-line"><span>Статус</span><strong>{statusLabel(selectedCar)}</strong></div>
        {#if selectedCar.isRent && !selectedCar.isJob}<div class="ap-data-line"><span>Аренда до</span><strong>{TimeFormat(selectedCar.date,"H:mm DD.MM.YYYY")}</strong></div>{/if}
        {#if canDeliver}<button type="button" class="ap-primary ap-deliver" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={deliver}>Доставить на парковку</button>{/if}
        {#if selectedCar.canLocate}<button type="button" class:ap-primary={!canDeliver} class:ap-secondary={canDeliver} onclick={locate}>Построить маршрут</button>{/if}
        {#if selectedCar.isRent}
            {#if !selectedCar.isJob}<button type="button" class="ap-secondary" onclick={()=>rent('datetime')}>Продлить аренду за ${format('money',selectedCar.rentPrice)}</button>{/if}
            <button type="button" class="ap-secondary" onclick={()=>rent('stoprent')}>Отказаться от аренды</button>
        {:else}
            {#each actions.filter(action=>visible(action,selectedCar,inGarage)) as action (action.func)}
                <button type="button" class="ap-secondary" onclick={()=>personal(action)}>{action.name}{#if action.func==='sell'}{format('money',selectedCar.sell)}{/if}</button>
            {/each}
        {/if}
        {#if selectedCar.status==='garage'||selectedCar.status==='assigned'}<p class="ap-explainer">Маршрут ведёт к назначенному гаражу. Забрать машину можно на месте.</p>{:else if selectedCar.status==='pending'}<p class="ap-explainer">Транспорт временно недоступен. Обновите список позднее.</p>{/if}
    </div>
</div>
