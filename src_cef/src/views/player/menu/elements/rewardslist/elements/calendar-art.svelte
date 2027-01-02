<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import { getPngUrl, getTypeToTitle } from './data';
    import CalendarIcon from './calendar-icon.svelte';
    export let item;
    let art = '';
    let title = '';
    $: {
        art='';title='';
        if(item?.status===1){
            try { title=getTypeToTitle(item.type,item.itemId); } catch { title=''; }
            if(item.type!==2&&item.type!==3){
                try { art=getPngUrl(item); } catch { art=''; }
            }
        }
    }
</script>
{#if item?.status===1}
    <div class="regal-calendar-received-art" title={title || item.desc || undefined}>
        {#if item.type===3}<CurrencyIcon variant="art" size="52px" label="Regal Coins"/>
        {:else if item.type===2}<span class="regal-reward-currency">$</span>
        {:else if art}<img src={art} alt={title || ''} />
        {:else}<CalendarIcon name="gift"/>{/if}
    </div>
{:else}
    <CalendarIcon name={item?.status===2||item?.status===4?'gift':'lock'}/>
{/if}
