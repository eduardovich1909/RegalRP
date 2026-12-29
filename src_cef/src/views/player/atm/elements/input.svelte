<script>
    import { executeClient } from 'api/rage';
    import { format } from 'api/formatter';
    export let activeMain;
    export let subdata;
    export let type;
    export let placeholder;
    export let menuItem;
    let value = '';
    $: accountNumber = /^сч[её]т зачисления$/i.test(placeholder);
    $: maxDigits=accountNumber?10:8;
    $: valid = /^\d+$/.test(value) && Number.isSafeInteger(Number(value)) && Number(value)>0 && Number(value)<=2147483647 && value.length<=maxDigits;
    $: limits = typeof subdata==='string' && /^-?\d+\/-?\d+\$?$/.test(subdata.trim()) ? subdata.trim().replace(/\$$/,'').split('/').map(Number) : null;
    const onNext = () => {if(!valid)return;executeClient("atmVal", value);value='';};
    const onPrev = () => {executeClient("atmCB", type, 0);value='';};
    const onInput = event => {value=event.currentTarget.value.replace(/\D/g,'').slice(0,maxDigits);event.currentTarget.value=value;};
</script>
<h1>{menuItem[activeMain]?.title ?? 'Операция'}</h1>
<p class="regal-atm-subtitle">{accountNumber?'Укажите счёт получателя':'Укажите сумму операции'}</p>
<form class="regal-atm-form" on:submit|preventDefault={onNext}>
    <div class="regal-atm-form-icon"><span class={'regal-atm-icon '+(menuItem[activeMain]?.icon??'ic-article-fill')} aria-hidden="true"></span></div>
    {#if limits}<div class="regal-atm-limits"><div><span>Баланс</span><strong>$ {format('money',limits[0])}</strong></div><div><span>Максимум</span><strong>$ {format('money',limits[1])}</strong></div></div>{/if}
    <label for="regal-atm-value">{placeholder || 'Сумма'}</label>
    <div class="regal-atm-field"><span>{accountNumber?'№':'$'}</span><input id="regal-atm-value" aria-label={placeholder || 'Сумма'} type="text" inputmode="numeric" autocomplete="off" maxlength={maxDigits} {value} on:input={onInput} placeholder={accountNumber?'Введите номер счёта':'0'}/></div>
    <div class="regal-atm-actions"><button type="button" class="regal-atm-secondary" on:click={onPrev}>Назад</button><button type="submit" class="regal-atm-primary" disabled={!valid}>Далее</button></div>
</form>
