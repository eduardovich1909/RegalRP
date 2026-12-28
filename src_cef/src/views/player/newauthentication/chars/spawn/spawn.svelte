<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { executeClient } from 'api/rage'
    import { spawnData, availableSpawnIds, stepSpawnId } from './options.mjs'

    export let UUID;
    export let FractionID;
    export let OrganizationID;
    export let houseId;
    export let isBan;
    export let DeleteData;
    //export let BankMoney;
    //export let CustomIsCreated;
    
    let selectSpawnId = spawnData.pos;
    let spawnConfirm = false;
    $: available = availableSpawnIds(houseId, FractionID, OrganizationID);
    $: if (!available.includes(selectSpawnId)) selectSpawnId = spawnData.pos;

    const onSelectSpawnId = (index) => {
        if (!available.includes(index)) return spawnData.none;
        selectSpawnId = index;
        spawnConfirm = false;
        return index;
    }

    const onKeyUp = (event) => {
		const { keyCode } = event;

        switch (keyCode) {
            case 13:
                if (event.target instanceof HTMLElement && event.target.closest('button,[role=button],input,textarea,select')) break;
                onSpawn ()
                break;
            case 37:
                onSelectSpawnIdToKey (-1);
                break;
            case 39:
                onSelectSpawnIdToKey (+1);
                break;
        }
    }

    const onSpawn = () => {
        if (isBan || DeleteData !== "-" || !available.includes(selectSpawnId) || !Number.isInteger(UUID) || UUID <= 0)
            return;

        executeClient ("client:OnSelectCharacterv2", UUID, selectSpawnId);
    }

    const onSelectSpawnIdToKey = (number) => {
        onSelectSpawnId(stepSpawnId(available, selectSpawnId, number));
    }

    const MouseUse = (toggled) => {
        executeClient ("client.camera.toggled", toggled);
    }
</script>

<svelte:window onkeyup={onKeyUp} />

{#if !isBan && DeleteData === "-"}
<div class="auth__center">
    <div class="auth__spawn_elements" onmouseenter={() => MouseUse (false)} onmouseleave={() => MouseUse (true)}>
        <div class="auth__spawn_element" onclick={() => onSelectSpawnId (spawnData.pos)} role="button" tabindex="0" aria-pressed={selectSpawnId === spawnData.pos} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} class:use={true} class:active={selectSpawnId == spawnData.pos}>
            <div>Место выхода</div>
            <div class="auth__small_text">Вы ничего не потеряете.</div>
            <span class="auth-exit-place"></span>
        </div>
        {#if houseId === "+"}
        <div class="auth__spawn_element" onclick={() => onSelectSpawnId (spawnData.house)} role="button" tabindex="0" aria-pressed={selectSpawnId === spawnData.house} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} class:use={true} class:active={selectSpawnId == spawnData.house}>
            {#if !spawnConfirm}
            <div class="box-column">
                <div>Дома</div>
                <div class="auth__small_text">Вы потеряете нелегальные предметы.</div>
            </div>
            <span class="auth-home"></span>
            {:else}
            <div class="auth__small_text">Вы потеряете нелегальные предметы</div>
            <div class="box-flex">
                <div class="auth__spawn_btn">
                    Да
                </div>
                <div class="auth__spawn_btn">
                    Нет
                </div>
            </div>
            {/if}
        </div>
        {/if}
        {#if FractionID > 0 || OrganizationID > 0}
        <div class="auth__spawn_element" onclick={() => onSelectSpawnId (spawnData.org)} role="button" tabindex="0" aria-pressed={selectSpawnId === spawnData.org} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} class:use={true} class:active={selectSpawnId == spawnData.org}>
            <div class="box-column">
                <div>Во фракции</div>
                <div class="auth__small_text">Вы потеряете нелегальные предметы.</div>
            </div>
            <span class="auth-fraction"></span>
        </div>
        {/if}
    </div>
    <div class="auth__buttons" onmouseenter={() => MouseUse (false)} onmouseleave={() => MouseUse (true)}>
        <div class="main__button_square box-center">
            <b>&#8592;</b>
        </div>
        <div class="main__button main_button_size_large" style="margin-right: 0" onclick={onSpawn} role="button" tabindex="0" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}>
            <div class="main__button_left box-center">Войти</div>
            <div class="main__button_right box-center">
                <div class="main__button_square box-center">
                    <span class="auth-arrow"></span>
                </div>
            </div>
        </div>
        <div class="main__button_square box-center">
            <b>&#8594;</b>
        </div>
    </div>
</div>
{/if}