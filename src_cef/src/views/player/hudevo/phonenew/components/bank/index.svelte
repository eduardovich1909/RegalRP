<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import Header from '../header.svelte';
    import HomeButton from '../homebutton.svelte';
    import { charBankMoney, charName } from 'store/chars';
    import { format } from 'api/formatter';
    import { onMessage } from '../../data';
    import { executeClient, executeClientToGroup } from 'api/rage';
    const findAtm=()=>{executeClient('gps.name','Ближайший банкомат');executeClientToGroup('close');};
    const bankMessages=()=>{onMessage(4386);executeClientToGroup('messageDefault',4386);};
</script>
<div class="regal-bank-screen">
    <Header light={false}/>
    <div class="regal-bank-content">
        <h2>Банк</h2>
        <div class="regal-bank-card">
            <span class="bank-mark">FLEECA</span>
            <small>Доступный баланс</small>
            <strong>$ {format('money',$charBankMoney)}</strong>
            <small>{$charName||'Владелец счёта'}</small>
        </div>
        <button type="button" class="regal-bank-action" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={bankMessages}>Сообщения банка <span>›</span></button>
        <button type="button" class="regal-bank-action" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={findAtm}>Найти банкомат <span>›</span></button>
        <p class="regal-bank-note">Переводы, наличные и оплата налогов доступны в банкоматах Fleeca.</p>
    </div>
    <HomeButton/>
</div>
