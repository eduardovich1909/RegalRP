<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    import { validate } from 'api/validation';
    import { executeClientToGroup } from 'api/rage'
    import { selectNumber } from './../../stores'

    export let updateView;
    export let onClosePopup = () => {};
    export let updateListContacts;

    export let numberValue;
    let nameValue = "";

    const onAddContact = () => {
        let check;

        check = validate("phonename", nameValue);
        if(!check.valid) {
            window.notificationAdd(4, 9, check.text, 3000);
            return;
        }

        const number = Number (numberValue);
        check = validate("phonenumber", number);
        if(!check.valid) {
            window.notificationAdd(4, 9, check.text, 3000);
            return;
        }

        executeClientToGroup ("addContact", number, nameValue);

        selectNumber.set (number);

        updateView ("contacts");

        if (typeof updateListContacts === "function")
            updateListContacts ();
    }
    import { fade } from 'svelte/transition'
    import { onInputFocus, onInputBlur } from "@/views/player/hudevo/phonenew/data";

    import { onDestroy } from 'svelte'
    onDestroy(() => {
        onInputBlur ();
    });
</script>


<div class="newphone__dial_popup" in:fade>
    <div class="newphone__dial_popupback">
        <div class="box-between">
            <div></div>
            <div class="phoneicons-add1" role="button" tabindex="0" data-keyboard-control aria-label="Закрыть добавление контакта" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onClosePopup}></div>
        </div>
        <div class="box-center">
            <div class="newphone__addcontact_image"></div>
        </div>
        <div class="newphone__addcontact_element">
            <div class="gray">{translateText('player2', 'Имя')}</div>
            <input type="text" class="newphone__addcontact_input" placeholder="Введите.." aria-label="Имя контакта" bind:value={nameValue} onfocus={onInputFocus} onblur={onInputBlur}>
        </div>
        <div class="newphone__addcontact_element">
            <div class="gray">{translateText('player2', 'Номер')}</div>
            <input type="text" class="newphone__addcontact_input" placeholder="Введите.." aria-label="Номер контакта" bind:value={numberValue} onfocus={onInputFocus} onblur={onInputBlur}>
        </div>
        <div class="newphone__addcontact_button" role="button" tabindex="0" data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onAddContact}>
            <div class="phoneicons-add1"></div>
            {translateText('player2', 'Добавить контакт')}
        </div>
    </div>
</div>