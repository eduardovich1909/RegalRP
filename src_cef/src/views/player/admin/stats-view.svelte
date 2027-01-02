<script>
    import {onDestroy} from 'svelte';
    import {otherStatsData} from 'store/account';
    import {executeClient} from 'api/rage';
    import Stats from '../menu/elements/stats.svelte';
    import './panel.css';
    export let viewData;
    $: uuid=Number(viewData?.uuid);
    $: exact=Number.isSafeInteger(uuid)&&uuid>0&&$otherStatsData?.UUID===uuid&&Boolean($otherStatsData.Name);
    const close=()=>executeClient('client.regal.admin.statsClose',uuid);
    onDestroy(()=>{
        window.accountStore.otherStatsData('{}');
        executeClient('client.regal.admin.statsClosed',uuid);
    });
</script>
<section class="regal-admin-overlay" aria-label="Просмотр статистики игрока">
    <div class="regal-admin-panel regal-admin-readonly">
        <main class="admin-main">
            <header><div><h1>Статистика игрока</h1>{#if exact}<p>{$otherStatsData.Name} · #{uuid}</p>{/if}</div><button type="button" onclick={close}><kbd>ESC</kbd> Закрыть</button></header>
            {#if exact}
                <div class="regal-character-content"><Stats visible={true} selectedTab="Статистика"/></div>
            {:else}<p class="admin-empty">Данные игрока недоступны.</p>{/if}
        </main>
    </div>
</section>
<style>
.regal-admin-readonly{display:flex;width:min(72vw,1340px);height:min(70vh,755px)}
.regal-admin-readonly .admin-main{width:100%;padding:24px}
.regal-admin-readonly header p{color:#aeb0b5;margin:5px 0}
</style>
