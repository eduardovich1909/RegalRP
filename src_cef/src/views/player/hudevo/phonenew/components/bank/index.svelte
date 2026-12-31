<script>
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    import Header from '../header.svelte';
    import HomeButton from '../homebutton.svelte';
    import { charBankMoney, charName, charSim } from 'store/chars';
    import { format } from 'api/formatter';
    import { onMessage, onInputFocus, onInputBlur } from '../../data';
    import { executeClient, executeClientToGroup } from 'api/rage';
    import { addListernEvent } from 'api/functions';
    import { onDestroy } from 'svelte';
    import './fleeca.sass';

    const findAtm=()=>{executeClient('gps.name','Ближайший банкомат');executeClientToGroup('close');};
    const bankMessages=()=>{onMessage(4386);executeClientToGroup('messageDefault',4386);};
    const validBalance=v=>Number.isSafeInteger(v)&&v>=0&&v<=2147483647;
    const validAmount=v=>Number.isSafeInteger(v)&&v>0&&v<=2147483647;
    const reserved=[112,911,101,228,333,4386,99999999,99999998,99999997,99999996,99999995,99999994,99999993,99999992,99999991];
    const validNumber=v=>Number.isSafeInteger(v)&&v>=1&&v<=999999999&&!reserved.includes(v);
    const money=v=>validBalance(v)?'$ '+format('money',v):'—';
    const newRequest=()=>Date.now().toString(36)+'-'+Math.random().toString(36).slice(2);
    const messages={
        invalid:'Проверьте номер и сумму.',
        recipient:'Получатель недоступен для перевода.',
        funds:'Недостаточно средств.',
        cooldown:'Следующий перевод доступен через несколько секунд.',
        unavailable:'Перевод недоступен. Попробуйте позже.',
        expired:'Срок подтверждения истёк. Создайте новый перевод.',
        unconfirmed:'Результат не подтверждён. Проверьте баланс перед повторным переводом.'
    };
    let stage='home',phone='',amount='',field='phone',status='',pending='',requested=null,quote=null,receipt=null,timer;
    let destroyed=false;
    $: hasSim=validNumber($charSim);
    $: canQuote=hasSim&&/^[1-9][0-9]{0,8}$/.test(phone)&&validNumber(Number(phone))&&Number(phone)!==$charSim&&
        /^[1-9][0-9]{0,9}$/.test(amount)&&validAmount(Number(amount))&&!pending;

    function clearTimer(){clearTimeout(timer);timer=null;}
    function cancelQuote(){
        if(quote&&stage!=='settling')executeClientToGroup('bank.confirm',newRequest(),quote.token,false);
        quote=null;
    }
    function home(){
        if(stage==='settling')return;
        clearTimer();cancelQuote();pending='';requested=null;receipt=null;status='';stage='home';onInputBlur();
    }
    function start(){
        if(!hasSim)return;
        status='';phone='';amount='';field='phone';stage='form';
    }
    function focus(which){field=which;onInputFocus();}
    function sanitize(v,max){return String(v??'').replace(/[^0-9]/g,'').slice(0,max);}
    function updatePhone(e){phone=sanitize(e.currentTarget.value,9);e.currentTarget.value=phone;status='';}
    function updateAmount(e){amount=sanitize(e.currentTarget.value,10);e.currentTarget.value=amount;status='';}
    function keypad(key){
        if(pending)return;
        const value=field==='phone'?phone:amount;
        const next=key==='⌫'?value.slice(0,-1):sanitize(value+key,field==='phone'?9:10);
        if(field==='phone')phone=next;else amount=next;
        status='';
    }
    function requestQuote(){
        if(!canQuote||stage!=='form')return;
        requested={number:Number(phone),amount:Number(amount)};
        pending=newRequest();status='';onInputBlur();
        const id=pending;
        timer=setTimeout(()=>{if(!destroyed&&stage==='form'&&pending===id){pending='';requested=null;status=messages.unavailable;}},12000);
        executeClientToGroup('bank.quote',pending,requested.number,requested.amount);
    }
    function quoteResponse(data){
        if(destroyed||stage!=='form'||!pending||!data||data.request!==pending)return;
        clearTimer();pending='';
        if(data.code!=='ready'){status=messages[data.code]||messages.unavailable;requested=null;return;}
        if(!requested||data.number!==requested.number||data.amount!==requested.amount||
            typeof data.token!=='string'||!/^[a-f0-9]{32}$/.test(data.token)||typeof data.name!=='string'||!data.name.trim()||data.name.length>101||
            data.fee!==0||!validBalance(data.balance)||data.balance<data.amount){status=messages.unavailable;requested=null;return;}
        quote=data;requested=null;stage='confirm';
        timer=setTimeout(()=>{if(!destroyed&&stage==='confirm'){cancelQuote();stage='form';status=messages.expired;}},30000);
    }
    function backToForm(){
        if(stage!=='confirm')return;
        clearTimer();cancelQuote();stage='form';status='';
    }
    function submit(){
        if(stage!=='confirm'||!quote||pending)return;
        clearTimer();pending=newRequest();stage='settling';status='';
        const id=pending;
        timer=setTimeout(()=>{
            if(!destroyed&&pending===id&&stage==='settling'){
                receipt={code:'unconfirmed',amount:quote.amount,name:quote.name};quote=null;pending='';stage='result';
            }
        },15000);
        executeClientToGroup('bank.confirm',pending,quote.token,true);
    }
    function transferResponse(data){
        if(destroyed||stage!=='settling'||!quote||!pending||!data||data.request!==pending||data.token!==quote.token||
            !['committed','expired','unconfirmed'].includes(data.code))return;
        clearTimer();receipt={code:data.code,amount:quote.amount,name:quote.name};pending='';quote=null;stage='result';
    }
    addListernEvent('phoneBankQuote',quoteResponse);
    addListernEvent('phoneBankTransfer',transferResponse);
    onDestroy(()=>{
        destroyed=true;clearTimer();cancelQuote();pending='';onInputBlur();
    });
</script>

<div id="regal-fleeca-bank" class="regal-bank-screen">
    <Header light={true}/>
    <div class="regal-bank-content">
        {#if stage==='home'}
            <h2 class="fleeca-brand"><span>FLEECA</span> BANK</h2>
            <div class="regal-bank-card">
                <small>На счёте</small>
                <strong>{money($charBankMoney)}</strong>
                <div class="fleeca-card-owner">
                    <div><b>{$charName||'—'}</b><small>Личный счёт</small></div>
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" aria-hidden="true"><rect x="4" y="5" width="16" height="14" rx="3"/><path d="M8 5v14m8-14v14M4 10h4m8 0h4M4 14h4m8 0h4"/></svg>
                </div>
            </div>
            <button type="button" class="regal-bank-action" disabled={!hasSim} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={start}>
                <span class="fleeca-action-icon"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor"><path d="M4 13h16M14 7l6 6-6 6M4 8h6"/></svg></span>
                <span class="fleeca-action-copy"><b>Перевести</b><small>{hasSim?'По номеру телефона':'Требуется SIM-карта'}</small></span><i>›</i>
            </button>
            <button type="button" class="regal-bank-action" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={findAtm}>
                <span class="fleeca-action-icon"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor"><rect x="3" y="4" width="18" height="16" rx="3"/><rect x="6.5" y="7.5" width="11" height="5" rx="1"/><path d="M8 16h8"/></svg></span><span class="fleeca-action-copy"><b>Найти банкомат</b></span><i>›</i>
            </button>
            <button type="button" class="regal-bank-action" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={bankMessages}>
                <span class="fleeca-action-icon"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor"><path d="M20 11.5c0 4.1-3.6 7.5-8 7.5-1.1 0-2.1-.2-3-.6L4 20l1.5-4A7.1 7.1 0 0 1 4 11.5C4 7.4 7.6 4 12 4s8 3.4 8 7.5Z"/><path d="M8 11.5h8"/></svg></span><span class="fleeca-action-copy"><b>Сообщения банка</b></span><i>›</i>
            </button>
        {:else if stage==='form'}
            <div class="fleeca-head"><button type="button" aria-label="Назад" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={home}>‹</button><b>Перевод</b></div>
            <label class="fleeca-field" class:active={field==='phone'}><span>Получатель</span>
                <input aria-label="Номер получателя" placeholder="Номер телефона" inputmode="numeric" autocomplete="off" disabled={!!pending} value={phone} oninput={updatePhone} onfocus={()=>focus('phone')} onblur={onInputBlur}/>
            </label>
            <label class="fleeca-field amount-field" class:active={field==='amount'}><span>Сумма</span>
                <div><em>$</em><input aria-label="Сумма перевода" placeholder="0" inputmode="numeric" autocomplete="off" disabled={!!pending} value={amount} oninput={updateAmount} onfocus={()=>focus('amount')} onblur={onInputBlur}/></div>
                <small>Доступно {money($charBankMoney)}</small>
            </label>
            <button type="button" class="fleeca-primary" disabled={!canQuote} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={requestQuote}>{pending?'Проверка…':'Продолжить'}</button>
            {#if status}<p class="fleeca-error" role="status">{status}</p>{/if}
            <div class="fleeca-keypad">
                {#each ['1','2','3','4','5','6','7','8','9','','0','⌫'] as key}
                    {#if key}<button type="button" aria-label={key==='⌫'?'Удалить цифру':key} disabled={!!pending} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=>keypad(key)}>{key}</button>{:else}<span></span>{/if}
                {/each}
            </div>
        {:else if (stage==='confirm'||stage==='settling')&&quote}
            <div class="fleeca-head"><button type="button" aria-label="Назад" disabled={stage==='settling'} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={backToForm}>‹</button><b>Подтверждение</b></div>
            <div class="fleeca-recipient"><span class="fleeca-person"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor"><circle cx="12" cy="8" r="4"/><path d="M4 21v-2a8 8 0 0 1 16 0v2"/></svg></span><b>{quote.name}</b><small>{quote.number}</small><strong>{money(quote.amount)}</strong></div>
            <div class="fleeca-summary"><small>Со счёта</small><div><b>Личный счёт</b><b>{money(quote.balance)}</b></div><div class="fleeca-fee"><small>Комиссия</small><small>{money(quote.fee)}</small></div></div>
            <button type="button" class="fleeca-primary" disabled={stage==='settling'} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={submit}>{stage==='settling'?'Выполняется…':'Перевести'}</button>
            <button type="button" class="fleeca-secondary" disabled={stage==='settling'} data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={backToForm}>Отмена</button>
        {:else if stage==='result'&&receipt}
            <div class="fleeca-head"><b>Перевод</b></div>
            <div class="fleeca-recipient" role="status">
                {#if receipt.code==='committed'}<span class="fleeca-person">✓</span><b>Перевод выполнен</b><small>{receipt.name}</small><strong>{money(receipt.amount)}</strong>
                {:else}<b>{receipt.code==='expired'?'Перевод не подтверждён':'Проверьте перевод'}</b><small>{messages[receipt.code]}</small>{/if}
            </div>
            <button type="button" class="fleeca-primary" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={home}>Готово</button>
        {/if}
    </div>
    <HomeButton/>
</div>
