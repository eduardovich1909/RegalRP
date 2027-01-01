<script>
    import {getPng} from '../inventory/getPng';
    let {reward=null,reached=false,premium=false,premiumActive=false,busy=false,collecting=false,onclaim=()=>{}}=$props();
    let art=$state(''),name=$state(''),value=$state('');
    function present(r){
        art='';name='';value='';
        if(!r||r.Type<0)return;
        const count=new Intl.NumberFormat('ru-RU').format(r.Count);
        if(r.Type===0){
            const item=window.getItem?.(r.ItemId);
            name=r.Name||item?.Name||'Предмет';value=count+' шт.';
            if(item)art=getPng({ItemId:r.ItemId,Data:r.Data},item)||'';
        }else if(r.Type===1){name=r.Name||(['','VIP Silver','VIP Gold','VIP Platinum','VIP Diamond'][r.ItemId]||'VIP');value=count+' дн.';}
        else if(r.Type===2){name=r.Name||'Игровая валюта';value='$'+count;}
        else if(r.Type===3){name=r.Name||'RedBucks';value=count+' RB';}
    }
    $effect(()=>present(reward));
</script>
<div class={"regal-bp-reward"+(premium?" premium":"")+(reached?" reached":"")+(reward?.Claimed===true?" claimed":"")+(!reward||reward.Type<0?" empty":"")}>
    {#if reward&&reward.Type>=0}
        <div class="regal-bp-art" aria-hidden="true">{#if art}<img src={art} alt="" onerror={()=>art=''}/>{:else if reward.Type===2}<span>$</span>{:else if reward.Type===3}<span>RB</span>{:else if reward.Type===1}<span>VIP</span>{:else}<span>◇</span>{/if}</div>
        <strong title={name}>{name}</strong><small>{value}</small>
        <!-- Only authoritative snapshot eligibility exposes a claim action. -->
        {#if !reward.Claimed && reached && (!premium||premiumActive)}
            <button type="button" class="regal-bp-claim" disabled={busy} aria-label="Получить награду" onclick={onclaim}>{collecting?'Получение…':'Получить'}</button>
        {:else}<span class="regal-bp-reward-state">{reward.Claimed?'Получено':'Закрыто'}</span>{/if}
    {:else}<span aria-label="Нет награды">—</span>{/if}
</div>
