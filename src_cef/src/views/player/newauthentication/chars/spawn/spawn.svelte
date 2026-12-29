<script>
    import { executeClient } from 'api/rage'
    import { spawnData, availableSpawnIds, stepSpawnId } from './options.mjs'
    import { onDestroy } from 'svelte';
    export let UUID;
    export let FractionID;
    export let OrganizationID;
    export let houseId;
    export let isBan;
    export let DeleteData;
    export let onBack;
    let selectSpawnId=spawnData.pos;
    let pending=false, timer;
    $: available=availableSpawnIds(houseId,FractionID,OrganizationID);
    $: if (!available.includes(selectSpawnId)) selectSpawnId=spawnData.pos;
    const locations={
        [spawnData.pos]:{title:"Место выхода",subtitle:"Продолжить с последней позиции. Предметы сохранятся.",icon:"auth-exit-place"},
        [spawnData.house]:{title:"Дома",subtitle:"Появиться у своей недвижимости. Незаконные предметы будут потеряны.",icon:"auth-home"},
        [spawnData.org]:{title:"Фракция или организация",subtitle:"Появиться на базе. Незаконные предметы будут потеряны.",icon:"auth-fraction"}
    };
    const onSelectSpawnId = index => {if(available.includes(index) && !pending) selectSpawnId=index;};
    const onSpawn = () => {
        if (pending || isBan || DeleteData !== "-" || !available.includes(selectSpawnId) || !Number.isInteger(UUID) || UUID <= 0) return;
        pending=true;
        executeClient("client:OnSelectCharacterv2", UUID, selectSpawnId);
        timer=setTimeout(()=>pending=false,1800);
    };
    onDestroy(()=>clearTimeout(timer));
    // A native Enter button fires on keydown. If that opens this screen,
    // the same keyup must not spawn the player without a second press.
    const pressedKeys = new Set();
    const onKeyDown = event => {
        if (event.repeat || event.target instanceof HTMLElement && event.target.closest("button,[role=button],input,textarea,select")) return;
        if ([13,37,39,27].includes(event.keyCode)) pressedKeys.add(event.keyCode);
    };
    const onKeyUp = event => {
        if (!pressedKeys.delete(event.keyCode)) return;
        if (event.target instanceof HTMLElement && event.target.closest("button,[role=button],input,textarea,select")) return;
        switch(event.keyCode) {
            case 13: onSpawn();break;
            case 37: onSelectSpawnId(stepSpawnId(available,selectSpawnId,-1));break;
            case 39: onSelectSpawnId(stepSpawnId(available,selectSpawnId,1));break;
            case 27: if(!pending)onBack();break;
        }
    };
    const MouseUse=toggled=>executeClient("client.camera.toggled",toggled);
</script>
<svelte:window onkeydown={onKeyDown} onkeyup={onKeyUp} onblur={()=>pressedKeys.clear()}/>
{#if !isBan && DeleteData === "-"}
    <section class="regal-spawn-stage" aria-label="Выбор места появления" onmouseenter={() => MouseUse(false)} onmouseleave={() => MouseUse(true)}>
        <button type="button" class="regal-spawn-back" onclick={onBack} disabled={pending}>← Назад к персонажу</button>
        <div class="regal-auth-eyebrow">ПОСЛЕДНИЙ ШАГ</div>
        <h2>Где появиться?</h2>
        <p>Выберите точку появления вашего персонажа.</p>
        <div class="regal-spawn-list">
            {#each available as id}
                <button type="button" class="regal-spawn-card" class:active={selectSpawnId === id} aria-pressed={selectSpawnId === id} disabled={pending} onclick={()=>onSelectSpawnId(id)}>
                    <span class="regal-spawn-icon {locations[id].icon}" aria-hidden="true"></span>
                    <div class="regal-spawn-card-content"><strong>{locations[id].title}</strong><small>{locations[id].subtitle}</small></div>
                    <span class="regal-spawn-radio" aria-hidden="true"></span>
                </button>
            {/each}
        </div>
        <button type="button" class="regal-auth-primary" onclick={onSpawn} disabled={pending}>{pending ? "Подключение…" : "Появиться в мире"} <span>→</span></button>
        <div class="regal-spawn-controls"><span><kbd class="regal-key">←</kbd> <kbd class="regal-key">→</kbd> Выбор</span><span><kbd class="regal-key">ENTER</kbd> Войти</span></div>
    </section>
{/if}
