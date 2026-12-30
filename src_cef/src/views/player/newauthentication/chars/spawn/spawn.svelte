<script>
    import { executeClient } from 'api/rage'
    import { spawnData, availableSpawnIds, stepSpawnId } from './options.mjs'
    import { onDestroy } from 'svelte';
    import SpawnMap from './spawn-map.svelte';
    import EnterHint from '../../start/enter-hint.svelte';
    import locationIcon from '../../art/location.svg';
    import homeIcon from '../../art/home.svg';
    import orgIcon from '../../art/organization.svg';
    import spawnIcon from '../../art/spawn-pin.svg';
    export let UUID;
    export let FractionID;
    export let OrganizationID;
    export let houseId;
    export let isBan;
    export let DeleteData;
    export let onBack;
    export let SpawnPreview = {};
    export let ForcedSpawn = false;
    let selectSpawnId=spawnData.pos;
    let pending=false, timer;
    $: available=availableSpawnIds(houseId,FractionID,OrganizationID);
    $: if (!available.includes(selectSpawnId)) selectSpawnId=spawnData.pos;
    const locations={
        [spawnData.pos]:{title:"Место выхода",subtitle:"Последняя сохранённая позиция",icon:locationIcon},
        [spawnData.house]:{title:"Дома",subtitle:"Собственная недвижимость",icon:homeIcon},
        [spawnData.org]:{title:"Фракция или организация",subtitle:"База организации",icon:orgIcon}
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
        if ([13,37,38,39,40,27].includes(event.keyCode)) pressedKeys.add(event.keyCode);
    };
    const onKeyUp = event => {
        if (!pressedKeys.delete(event.keyCode)) return;
        if (event.target instanceof HTMLElement && event.target.closest("button,[role=button],input,textarea,select")) return;
        switch(event.keyCode) {
            case 13: onSpawn();break;
            case 37: case 38: onSelectSpawnId(stepSpawnId(available,selectSpawnId,-1));break;
            case 39: case 40: onSelectSpawnId(stepSpawnId(available,selectSpawnId,1));break;
            case 27: if(!pending)onBack();break;
        }
    };
    const MouseUse=toggled=>executeClient("client.camera.toggled",toggled);
</script>
<svelte:window onkeydown={onKeyDown} onkeyup={onKeyUp} onblur={()=>pressedKeys.clear()}/>
{#if !isBan && DeleteData === "-"}
    <section class="regal-figma-spawn" aria-label="Выбор места появления" onmouseenter={() => MouseUse(false)} onmouseleave={() => MouseUse(true)}>
        <main class="regal-figma-stage">
            <section class="regal-figma-auth regal-figma-spawn-list">
                <h2 class="regal-figma-title" aria-label="Где появиться?">ВЫБОР СПАВНА</h2>
                <div class="regal-figma-glass">
                <div class="regal-figma-spawn-cards">
                    {#each available as id}
                        <button type="button" class="regal-spawn-card regal-figma-spawn-card" class:active={selectSpawnId === id} aria-pressed={selectSpawnId === id} disabled={pending} onclick={()=>onSelectSpawnId(id)}>

                            <img src={locations[id].icon} alt=""/>
                            <div class="regal-figma-spawn-label"><strong>{locations[id].title}</strong><small>{SpawnPreview?.[id]?.label || locations[id].subtitle}</small></div>
                        </button>
                    {/each}
                </div>
                {#if ForcedSpawn}<p class="regal-figma-note">Место появления будет определено сервером.</p>
                {:else if selectSpawnId!==spawnData.pos}<p class="regal-figma-note">Незаконные предметы будут потеряны.</p>{/if}
                <button type="button" class="regal-figma-primary" onclick={onSpawn} disabled={pending}><img src={spawnIcon} alt=""/><span>{pending?"Подключение…":"Появиться в мире"}</span><EnterHint/></button>
                </div>
            </section>
        </main>
        {#if !ForcedSpawn}<SpawnMap {available} preview={SpawnPreview} selected={selectSpawnId} onSelect={onSelectSpawnId} {locations}/>{/if}
        <footer class="regal-figma-footer regal-figma-spawn-footer"><button type="button" class="regal-spawn-back" onclick={onBack} disabled={pending}><kbd>Esc</kbd> Назад к персонажу</button><span><kbd>↑</kbd> <kbd>↓</kbd> Выбор локации</span></footer>
    </section>
{/if}
