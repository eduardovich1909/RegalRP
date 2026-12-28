<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { translateText } from 'lang'
    export let charid;

    import InputCustom from 'components/input/oneInput.svelte'
    import { selectIndex, selectType, settings } from './../store.js';
    import { gender, updateGender, updateIndex, FirstName, updateFirstName, LastName, updateLastName } from 'store/customization';
    
    let FirstNameLocal = "";
    $: if (FirstNameLocal) {
        updateFirstName (FirstNameLocal)
    }

    FirstName.subscribe(value => {
        FirstNameLocal = value;
    });

    let LastNameLocal = "";
    $: if (LastNameLocal) {
        updateLastName (LastNameLocal)
    }

    LastName.subscribe(value => {
        LastNameLocal = value;
    });

    const onSelectChar = () => {
        updateIndex (charid);
        selectIndex.set (charid);
        selectType.set (settings.create);
    }
    
</script>

<div class="auth__characters_block" class:active={$selectIndex === charid}>
    <div class="auth__characters_character" role="button" tabindex="0" aria-pressed={$selectIndex === charid} aria-label={"Создать персонажа, слот " + (charid + 1)} onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onSelectChar}>
        <div class="box-column">
            <b>{translateText('player2', 'Создать')}</b>
            <div>{translateText('player2', 'Персонажа')}</div>
        </div>
        <div class="auth__characters_circle orange">
            <div class="auth__characters_circle_text">
                <b class="auth-plus"></b>
            </div>
        </div>
    </div>
    <div class="auth__characters_hover column" aria-hidden={$selectIndex !== charid}>
        <div class="box-between w-100">
            <div class="auth__characters_button" class:active={$gender} role="button" tabindex={$selectIndex === charid ? 0 : -1} aria-pressed={$gender} aria-label="Мужчина" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => $selectIndex === charid && updateGender (charid, true)}>
                <div class="box red box-center">
                    <span class="auth-female"></span>
                </div>
                <div>{translateText('player2', 'Мужчина')}</div>
            </div>
            <div class="auth__characters_button" class:active={!$gender} role="button" tabindex={$selectIndex === charid ? 0 : -1} aria-pressed={!$gender} aria-label="Женщина" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={() => $selectIndex === charid && updateGender (charid, false)}>
                <div class="box box-center">
                    <span class="auth-man"></span>
                </div>
                <div>{translateText('player2', 'Женщина')}</div>
            </div>
        </div>
        <InputCustom cl="auth__characters_input" setValue={(value) => FirstNameLocal = value} value={FirstNameLocal} placeholder="Имя" type="text" />
        <InputCustom cl="auth__characters_input" setValue={(value) => LastNameLocal = value} value={LastNameLocal} placeholder="Фамилия" type="text" />
        <!--<input class="auth__characters_input" placeholder="Имя" bind:value={FirstNameLocal}>
        <input class="auth__characters_input" placeholder="Фамилия" bind:value={LastNameLocal}>-->
    </div>
</div>