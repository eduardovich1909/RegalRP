<script>
    import {vehicleIdentity} from "api/vehicle-identity.mjs";
    import VehicleTitle from "components/VehicleTitle.svelte";
    import {getPng} from '../inventory/getPng';
    import {ItemId} from 'json/itemsInfo.js';
    import CaseSymbol from '@/views/donate/main/elements/roulette/case-symbol.svelte';
    import RewardIllustration from '@/views/donate/main/elements/roulette/reward-illustration.svelte';
    const caseKeys=new Map(Array.from({length:22},(_,index)=>[ItemId[`Case${index}`],`keys_${index===8?9:index===9?10:index===10?8:index}`]));

    let {reward=null,showArt=true,reached=false,premium=false,premiumActive=false,busy=false,collecting=false,onclaim=()=>{}}=$props();
    let isRL=$state(false);
    let art=$state(''),name=$state(''),value=$state(''),caseKey=$state('');
    function present(r){
        art='';name='';value='';caseKey='';isRL=false;
        if(!r||r.Type<0)return;
        const count=new Intl.NumberFormat('ru-RU').format(r.Count);
        if(r.Type===0){
            const item=window.getItem?.(r.ItemId);
            name=r.Name||item?.Name||'Предмет';value=count+' шт.';
            if(r.ItemId===ItemId.CarCoupon){const identity=vehicleIdentity(r.Data);if(identity.name){name=identity.name;isRL=identity.isRL;}}
            caseKey=caseKeys.get(r.ItemId)||'';
            if(item&&!caseKey)art=getPng({ItemId:r.ItemId,Data:r.Data},item)||'';
        }else if(r.Type===1){name=r.Name||(['','VIP Silver','VIP Gold','VIP Platinum','VIP Diamond'][r.ItemId]||'VIP');value=count+' дн.';}
        else if(r.Type===2){name=r.Name||'Игровая валюта';value='$'+count;}
        else if(r.Type===3){name=r.Name||'RedBucks';value=count+' RB';}
    }
    $effect(()=>present(reward));
</script>
<div class={"regal-bp-reward"+(premium?" premium":"")+(reached?" reached":"")+(reward?.Claimed===true?" claimed":"")+(!reward||reward.Type<0?" empty":"")}>
    {#if reward&&reward.Type>=0}
        <div class="regal-bp-art" aria-hidden="true">{#if !showArt}<span class="regal-bp-art-offscreen" aria-hidden="true"></span>{:else if caseKey}<CaseSymbol image={caseKey}/>{:else if art}<img src={art} alt="" loading="lazy" onerror={()=>art=''}/>{:else if reward.Type===2}<RewardIllustration kind="cash" title={name} artId={'bp-'+reward.Id+'-'+premium}/>{:else if reward.Type===3}<RewardIllustration kind="rb" title={name} artId={'bp-'+reward.Id+'-'+premium}/>{:else if reward.Type===1}<RewardIllustration kind="vip" title={name} artId={'bp-'+reward.Id+'-'+premium}/>{:else}<span>◇</span>{/if}</div>
        <strong><VehicleTitle {name} {isRL}/></strong><small>{value}</small>
        <!-- Only authoritative snapshot eligibility exposes a claim action. -->
        {#if !reward.Claimed && reached && (!premium||premiumActive)}
            <button type="button" class="regal-bp-claim" disabled={busy} aria-label="Получить награду" onclick={onclaim}>{collecting?'Получение…':'Получить'}</button>
        {:else}<span class="regal-bp-reward-state"><i aria-hidden="true">{reward.Claimed?'✓':'•'}</i><span>{reward.Claimed?'Получено':'Закрыто'}</span></span>{/if}
    {:else}<span aria-label="Нет награды">—</span>{/if}
</div>
