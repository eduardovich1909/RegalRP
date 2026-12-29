<script>
    import { accountData, accountLogin } from 'store/account'
    import { selectChar, selectType, selectIndex, settings } from './../store.js';
    import { updateIndex } from 'store/customization';
    import CharacterMain from './characterMain.svelte'
    import { executeClient } from 'api/rage'

    // Keep every existing character (including legacy slots), expose only the
    // normal three new slots. Never auto-spawn: the player chooses explicitly.
    $: slots = ($accountData?.charsSlot || []).map((uuid,index)=>({index,uuid,char:$accountData.chars?.[uuid]?.Data ? $accountData.chars[uuid] : uuid})).filter(s=>s.index<3 || s.char?.Data);
    function selectSlot(slot) {
        if (!slot) return;
        selectIndex.set(slot.index);
        updateIndex(slot.index);
        if (slot.char?.Data) {selectChar.set(slot.char);selectType.set(settings.char);}
        else if (slot.char === -1) {selectChar.set(false);selectType.set(settings.create);}
        else if (slot.char === -2) {selectChar.set(false);selectType.set(settings.buy);}
    }
    function sync(data, currentSlots, currentIndex) {
        const selected = currentSlots.find(s => s.index === currentIndex && (s.char?.Data || s.char === -1 || s.char === -2));
        if (selected) {
            if (selected.char?.Data) { selectChar.set(selected.char); selectType.set(settings.char); }
            else if (selected.char === -1) { selectChar.set(false); selectType.set(settings.create); }
            else if (selected.char === -2) { selectChar.set(false); selectType.set(settings.buy); }
            return;
        }
        selectSlot(currentSlots.find(s=>s.char?.Data?.UUID === data.LastSelectCharUUID && s.char.Data.DeleteData === "-") || currentSlots.find(s=>s.char?.Data) || currentSlots.find(s=>s.char === -1) || currentSlots.find(s=>s.char === -2));
    }
    $: sync($accountData, slots, $selectIndex);
    const MouseUse = (toggled) => executeClient("client.camera.toggled", toggled);
</script>

<section class="regal-character-list" aria-label="Выбор персонажа" onmouseenter={() => MouseUse(false)} onmouseleave={() => MouseUse(true)}>
    <div class="regal-auth-eyebrow">ВАШИ ПЕРСОНАЖИ</div>
    <h2>Выбери персонажа</h2>
    <p>{$accountLogin && $accountLogin !== -99 ? $accountLogin : 'Личный аккаунт'} · {slots.filter(s=>s.char?.Data).length} создано</p>
    {#each slots as slot (slot.index)}
        <CharacterMain charid={slot.index} char={slot.char} />
    {/each}
</section>
