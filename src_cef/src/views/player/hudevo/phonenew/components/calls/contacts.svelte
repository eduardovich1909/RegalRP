<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    import { charSim, charName } from 'store/chars';
    import { executeClientToGroup, executeClientAsyncToGroup } from 'api/rage'
    import { selectNumber } from './../../stores'

    export let updateView;

    import AddContact from "./addContact.svelte";
    import SelectContact from "./selectContact.svelte";

    let searchText = "";

    let isPopup = false;

    let contactsData = [];
    let contactsSystemData = [];

    const filterCheckSystem = (data) => {

        let success = false;
        data.forEach(el => {
            success = el.IsSystem;
        });
        return success;
    }

    const ruCollator = new Intl.Collator('ru-RU');
    const updateListContacts = () => {
        isPopup = false;

        executeClientAsyncToGroup("getContacts").then((result) => {
            if (result && typeof result === "string") {
                result = JSON.parse(result);
                
                result = result.sort((a, b) => ruCollator.compare(a.Name, b.Name));

                contactsData = result.filter(el => !filterCheckSystem(el.List));
                contactsSystemData = result.filter(el => filterCheckSystem(el.List));
            }
        });
    }

    updateListContacts ();

    const onSelectContact = (number, isMessageDefault = false) => {
        selectNumber.set (number);

        if (isMessageDefault)
            executeClientToGroup("messageDefault", number);
    }

    const matchesContact=(row,text)=>!text?.trim()||[row.Name,row.Number].some(value=>String(value??'').toLocaleLowerCase().includes(text.trim().toLocaleLowerCase()));
    const filterCheck=(rows,text)=>rows.some(row=>matchesContact(row,text));
    const initials=name=>String(name??'').trim().split(/\s+/).slice(0,2).map(s=>s[0]??'').join('').toUpperCase()||'•';
    import { fade } from 'svelte/transition'
    import { onInputFocus, onInputBlur } from "@/views/player/hudevo/phonenew/data";

    import { onDestroy } from 'svelte'
    onDestroy(() => {
        onInputBlur ();
    });
</script>
<div class="newphone__contacts" in:fade>
    {#if isPopup}
        <AddContact onClosePopup={() => isPopup = false} numberValue={$selectNumber} {updateView} {updateListContacts} />
    {:else if $selectNumber !== null}
        <SelectContact {updateListContacts} onAddRequested={() => isPopup = true} />
    {:else}
        <div class="box-center box-between w-1 newphone__project_padding16">
            <div class="newphone__maps_header">{translateText('player2', 'Контакты')}</div>
            <div class="newphone__contacts_circle" role="button" tabindex="0" data-keyboard-control aria-label={translateText('player2', "Добавить контакт")} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => isPopup = true}>+</div>
        </div>
        <div class="newphone__contacts_inputblock newphone__project_padding16">
            <div class="phoneicons-loop"></div>
            <input type="text" class="newphone__contacts_input" placeholder="Поиск" bind:value={searchText} onfocus={onInputFocus} onblur={onInputBlur}>
        </div>
        <div class="newphone__contacts_info newphone__project_padding16">
            <div class="newphone__contacts_avatar phoneicons-contacts" aria-hidden="true"></div>
            <div class="box-column">
                <div>{$charName || 'Мой профиль'}</div>
                <div class="gray">Мой номер: {$charSim == -1 ? "Нет сим-карты" : $charSim}</div>
            </div>
        </div>
        <div class="newphone__contacts_list">
            <div class="newphone__contacts_categorie">{translateText('player2', 'Службы')}</div>
            {#each contactsSystemData as letterData}
                {#each letterData.List as contactData}
                    {#if !contactData.IsNotShow && matchesContact(contactData,searchText)}
                    <div class="newphone__contacts_element"
                         role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=> onSelectContact (contactData.Number, true)}>{contactData.Name}</div>
                    {/if}
                {/each}
            {/each}
            {#each contactsData.filter(el => filterCheck(el.List, searchText)) as letterData}
                <div class="newphone__contacts_categorie">{letterData.Name}</div>
                {#each letterData.List.filter(row=>matchesContact(row,searchText)) as contactData}
                    <div class="newphone__contacts_element"
                         role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={()=> onSelectContact (contactData.Number)}><span class="regal-contact-initial" aria-hidden="true">{initials(contactData.Name)}</span>{contactData.Name}</div>
                {/each}
            {/each}
        </div>
    {/if}
</div>