<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    export let onSlotMouseDown = undefined;
    export let onSlotMouseUp = undefined;
    export let onSlotMouseEnter = undefined;
    export let onSlotMouseLeave = undefined;
    export let onOpenMenu = null;
    $: canOpenMenu = Boolean(onOpenMenu && item?.ItemId && item.use);
    const onSlotClick = (event) => {
        if (canOpenMenu && event.detail === 0) onOpenMenu(event);
    };

    import { ItemType, itemsInfo, ItemId } from 'json/itemsInfo.js'
    import { getPng } from './getPng.js'

    export let item;
    export let defaultIcon;
    export let defaultName;
    export let defaultStyle;

    const unknownItem = { Name: "Предмет", functionType: 0 };
    let iconInfo = unknownItem;
    $: iconInfo = itemsInfo[item?.ItemId] || unknownItem;
    $: itemData = String(item?.Data ?? "");
        
    const Bool = (text) => {
        return String(text).toLowerCase() === "true";
    }

    const GetClothesClass = (_iconInfo, _item) => {
        if (_iconInfo.functionType === ItemType.Clothes && _item.ItemId != -5 && _item.ItemId != -9 && _item.ItemId != -1 && String(_item.Data ?? "").split("_").length >= 2) {
            return Bool(String(_item.Data ?? "").split("_")[2]) ? "clothesM" : "clothesF"
        }
        return "";
    }

</script>
{#snippet itemContent()}
        <!-- {#if index != -1}<div class="id">{index}</div>{/if} -->
        <span class="item-png" style="background-image: url({getPng(item, iconInfo)})"></span>
        <!-- {#if iconInfo.Icon !== "-"}<span class={`${iconInfo.Icon} icon`} />{/if} -->
        {#if defaultIcon === undefined && item.Count > 1 && item.ItemId !== 19 && iconInfo.functionType !== ItemType.Clothes && iconInfo.functionType !== ItemType.Weapons}<div class="count">{item.Count}</div>{/if}
        {#if (item.ItemId === 19) && itemData.split("_") && itemData.split("_").length >= 1}<div class="count">{itemData.split("_")[0]}</div>{/if}
        {#if defaultIcon === undefined && iconInfo.functionType === 1 && item.ItemId != -5 && item.ItemId != -9 && item.ItemId != -1 && itemData.split("_").length >= 2}<div class="count">{Bool(itemData.split("_")[2]) ? "М" : "Ж"}</div>{/if}
        {#if defaultIcon === undefined && item.ItemId == -9}<div class="count">x{item.Data}</div>{/if}
        {#if defaultIcon === undefined && item.ItemId == ItemId.SimCard}<div class="count">{item.Data}</div>{/if}
        {#if defaultIcon === undefined && item.ItemId == ItemId.VehicleNumber}<div class="count">{item.Data}</div>{/if}
{/snippet}
{#if item && item.ItemId != 0 && canOpenMenu}
    <div class="box-item {defaultStyle} {GetClothesClass (iconInfo, item)}" class:active={item.active} class:anim={item.anim} class:noAnim={!item.anim} class:noUse={!item.use}
        role="button" tabindex="0"
        aria-label={(iconInfo?.Name || "Предмет") + (item.Count > 1 ? ", " + item.Count + " шт." : "")}
        data-keyboard-control
        onclick={onSlotClick} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp}
        onmousedown={onSlotMouseDown} onmouseup={onSlotMouseUp} onmouseenter={onSlotMouseEnter} onmouseleave={onSlotMouseLeave}>
        {@render itemContent()}
    </div>
{:else if item && item.ItemId != 0}
    <div class="box-item {defaultStyle} {GetClothesClass (iconInfo, item)}" class:active={item.active} class:anim={item.anim} class:noAnim={!item.anim} class:noUse={!item.use} onmousedown={onSlotMouseDown} onmouseup={onSlotMouseUp} onmouseenter={onSlotMouseEnter} onmouseleave={onSlotMouseLeave}>
        {@render itemContent()}
    </div>
{:else}
    <div class="box-item gray {defaultStyle}" class:active={item.active} class:anim={item.anim} class:noAnim={!item.anim} class:noUse={!item?.use} class:hover={item?.hover} title={defaultName || undefined} onmousedown={onSlotMouseDown} onmouseup={onSlotMouseUp} onmouseenter={onSlotMouseEnter} onmouseleave={onSlotMouseLeave}>
        <!-- {#if index != -1}<div class="id">{index}</div>{/if} -->
        {#if defaultIcon != undefined}<span class="{defaultIcon} icon"></span>{/if}
        {#if defaultName != undefined}<div class="box-item-name">{defaultName} </div>{/if}
    </div>
{/if}
