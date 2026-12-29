<script>
    export let charid;
    import InputCustom from 'components/input/oneInput.svelte';
    import { selectIndex, selectType, settings, selectChar } from './../store.js';
    import { gender, updateGender, updateIndex, FirstName, updateFirstName, LastName, updateLastName } from 'store/customization';
    const onGender=async value=>{
        const first=$FirstName || "", last=$LastName || "";
        if($selectIndex !== charid || $gender === value)return;
        await updateGender(charid,value);
        if($selectIndex === charid && $gender === value){updateFirstName(first);updateLastName(last);}
    };
    const onSelectChar=()=>{
        updateIndex(charid);
        selectChar.set(false);
        selectIndex.set(charid);
        selectType.set(settings.create);
    };
</script>

<article class="regal-character-card" class:active={$selectIndex === charid}>
    <button type="button" class="regal-character-card-main" aria-pressed={$selectIndex === charid} aria-label={"Создать персонажа, слот " + (charid + 1)} onclick={onSelectChar}>
        <div><small>СЛОТ {charid + 1}</small><strong>Создать персонажа</strong><em>Свободное место</em></div>
        <span class="regal-character-card-symbol">+</span>
    </button>
    {#if $selectIndex === charid}
        <div class="regal-character-card-detail">
            <div class="regal-field-label">Пол персонажа</div>
            <div class="regal-gender-row">
                <button type="button" class:active={$gender} aria-pressed={$gender} onclick={() => onGender(true)}>Мужчина</button>
                <button type="button" class:active={!$gender} aria-pressed={!$gender} onclick={() => onGender(false)}>Женщина</button>
            </div>
            <div class="regal-field-label">Имя</div>
            <InputCustom cl="auth__characters_input" setValue={value => $selectIndex === charid && updateFirstName(value)} value={$FirstName} placeholder="Имя" type="text" />
            <div class="regal-field-label">Фамилия</div>
            <InputCustom cl="auth__characters_input" setValue={value => $selectIndex === charid && updateLastName(value)} value={$LastName} placeholder="Фамилия" type="text" />
        </div>
    {/if}
</article>
