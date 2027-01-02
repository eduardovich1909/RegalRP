<script>
    import { executeClient } from 'api/rage';
    import { onDestroy } from 'svelte';
    import { format } from 'api/formatter';
    export let activeMain;
    export let subdata;
    export let type;
    export let placeholder;
    export let menuItem;
    export let cashToken='';
    export let cashResult=null;
    let value='',pending=false,outcome=null,timer;
    $: cashMode=[0,1].includes(activeMain);
    $: if(cashResult&&cashResult.token===cashToken&&cashResult!==outcome){clearTimeout(timer);pending=false;outcome=cashResult;}
    onDestroy(()=>clearTimeout(timer));
    $: accountNumber = /^сч[её]т зачисления$/i.test(placeholder);
    $: maxDigits=accountNumber?10:8;
    $: valid = /^\d+$/.test(value) && Number.isSafeInteger(Number(value)) && Number(value)>0 && Number(value)<=2147483647 && value.length<=maxDigits && !pending && !outcome && (!cashMode || /^[a-f0-9]{32}$/.test(cashToken));
    $: limits = typeof subdata==='string' && /^-?\d+\/-?\d+\$?$/.test(subdata.trim()) ? subdata.trim().replace(/\$$/,'').split('/').map(Number) : null;
    const onNext = () => {
        if(!valid||pending||outcome)return;
        if(cashMode){
            pending=true;
            timer=setTimeout(()=>{pending=false;outcome={token:cashToken,status:'uncertain'};},15000);
            executeClient("atmVal", value, cashToken);
        }else{executeClient("atmVal", value);value='';}
    };
    const onPrev = () => {if(pending)return;executeClient("atmCB", type, 0);value='';};
    const onInput = event => {value=event.currentTarget.value.replace(/\D/g,'').slice(0,maxDigits);event.currentTarget.value=value;};
</script>
<h1>{menuItem[activeMain]?.title ?? 'Операция'}</h1>
<p class="regal-atm-subtitle">{accountNumber?'Укажите счёт получателя':'Укажите сумму операции'}</p>
<form class="regal-atm-form" on:submit|preventDefault={onNext}>
    <div class="regal-atm-form-icon"><span class={'regal-atm-icon '+(menuItem[activeMain]?.icon??'ic-article-fill')} aria-hidden="true"></span></div>
    {#if outcome}
        <div class="regal-atm-cash-result" data-status={outcome.status} role="status" aria-live="polite">
            {#if outcome.status==='committed'}
                <strong>{activeMain===0?'Счёт пополнен':'Наличные выданы'}</strong>
                <div class="regal-atm-limits"><div><span>Сумма операции</span><strong>$ {format('money',outcome.amount)}</strong></div><div><span>Баланс счёта</span><strong>$ {format('money',outcome.bank)}</strong></div></div>
                <span>Наличные: $ {format('money',outcome.cash)}</span>
            {:else if outcome.status==='rejected'}
                <strong>Операция не выполнена</strong><span>Проверьте сумму, доступный баланс и местоположение у банкомата.</span>
            {:else}
                <strong>Результат не подтверждён</strong><span>Проверьте фактический баланс перед повторной операцией.</span>
            {/if}
        </div>
        <div class="regal-atm-actions"><button type="button" class="regal-atm-primary regal-atm-done" on:click={onPrev}>Готово</button></div>
    {:else}
    {#if limits}<div class="regal-atm-limits"><div><span>Баланс</span><strong>$ {format('money',limits[0])}</strong></div><div><span>Максимум</span><strong>$ {format('money',limits[1])}</strong></div></div>{/if}
    <label for="regal-atm-value">{placeholder || 'Сумма'}</label>
    <div class="regal-atm-field"><span>{accountNumber?'№':'$'}</span><input id="regal-atm-value" aria-label={placeholder || 'Сумма'} type="text" inputmode="numeric" autocomplete="off" maxlength={maxDigits} {value} disabled={pending} on:input={onInput} placeholder={accountNumber?'Введите номер счёта':'0'}/></div>
    <div class="regal-atm-actions"><button type="button" class="regal-atm-secondary" disabled={pending} on:click={onPrev}>Назад</button><button type="submit" class="regal-atm-primary" disabled={!valid}>{pending?'Проверка…':'Далее'}</button></div>
    {/if}
</form>
