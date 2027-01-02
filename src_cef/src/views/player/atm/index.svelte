<script>
    import { onDestroy } from 'svelte';
    import { executeClient } from 'api/rage';
    import { format } from 'api/formatter';
    import { charBankMoney } from 'store/chars';
    import './css/main.css';
    import Business from './elements/business.svelte';
    import Input from './elements/input.svelte';
    import Menu from './elements/menu.svelte';

    export let viewData;
    const menuItem = [
        {title:'Пополнить счёт', icon:'ic-user-shared-fill'},
        {title:'Снять наличные', icon:'ic-user-received-fill'},
        {title:'Налог на недвижимость', icon:'ic-home-fill'},
        {title:'Налог на бизнес', icon:'ic-store-fill'},
        {title:'Перевод средств', icon:'ic-article-fill'}
    ];
    let type = 1, subdata = [], activeMain = 0, placeholder = '', revision = 0, alive = true, cashToken = '', cashResult = null;
    let profileHolder = viewData?.holder ?? '—';
    $: number = viewData?.number ?? '—';
    $: holder = viewData?.holder ?? '—';
    $: if(type===1 && viewData?.holder)profileHolder=viewData.holder;
    $: taxContext=type===2&&[2,3].includes(activeMain)&&typeof subdata==='string'&&/^-?\d+\/-?\d+\$?$/.test(subdata.trim());
    $: shownBalance=taxContext?Number(subdata.split('/')[0]):$charBankMoney;
    const reset = () => {if(!alive)return;type=1;subdata=[];placeholder='';activeMain=0;cashToken='';cashResult=null;revision++;};
    const controller = {
        open(data) {
            if(!alive || !Array.isArray(data) || ![1,2,3].includes(data[0]))return;
            if(data[0]===1){reset();return;}
            type=data[0];subdata=data[1]??[];placeholder=typeof data[2]==='string'?data[2]:'';
            cashToken=typeof data[3]==='string'&&/^[a-f0-9]{32}$/.test(data[3])?data[3]:'';cashResult=null;revision++;
        },
        cashResult(data) {
            if(!alive||type!==2||!cashToken||data?.token!==cashToken||
                !['committed','rejected','uncertain'].includes(data.status))return;
            cashResult=data;
        },
        reset
    };
    window.atm=controller;
    onDestroy(()=>{alive=false;});
    const onSelectMain = (index) => {
        if(index!==-1)activeMain=index;
        executeClient("atmCB", type, index);
    };
    const onKeyDown = event => {if(event.key==='Escape'&&!event.repeat){event.preventDefault();onSelectMain(-1);}};
</script>
<svelte:window on:keydown={onKeyDown}/>

<div class="rd-body-inventory-u regal-atm">
    <header class="regal-atm-header">
        <div class="regal-atm-brand"><strong>FLEECA</strong><span>БАНКОМАТ</span></div>
        <div class="regal-atm-profile"><strong>{profileHolder}</strong><button type="button" class="regal-atm-exit" on:click={()=>onSelectMain(-1)}>Выйти <kbd>ESC</kbd></button></div>
    </header>
    <main class="module_atm page regal-atm-panel">
        <section class="regal-atm-operation">
            {#if type===1}
                <Menu {menuItem} {onSelectMain}/>
            {:else if type===2}
                {#key revision}<Input {menuItem} {type} {subdata} {activeMain} {placeholder} {cashToken} {cashResult}/>{/key}
            {:else if type===3}
                <Business {subdata} {type}/>
            {/if}
        </section>
        <aside class="regal-atm-account" aria-label="Данные счёта">
            <h2>{taxContext?(activeMain===2?'Счёт недвижимости':'Счёт бизнеса'):'Ваш счёт'}</h2>
            <div class="regal-atm-balance"><span>Баланс счёта</span><strong>$ {format("money", shownBalance)}</strong><small>FLEECA BANK</small></div>
            <div class="regal-atm-details">
                <div><span>{taxContext?'Объект':'Номер счёта'}</span><strong>{number}</strong></div>
                <div><span>Владелец счёта</span><strong>{holder}</strong></div>
            </div>
            <div class="regal-atm-note"><strong>Завершите обслуживание</strong><span>Чтобы вернуться в игровой мир</span></div>
        </aside>
    </main>
</div>
