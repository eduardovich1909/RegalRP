<script>
    import { buttonKeyDown, buttonKeyUp } from "api/keyboard-access.mjs";
    import { currentPage, selectNumber } from '../stores'

    const onMain = () => {
        currentPage.set("mainmenu")
        selectNumber.set(null)
    }
</script>
<div class="newphone__homebutton" role="button" tabindex="0" data-keyboard-control aria-label="Главный экран телефона" onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick={onMain}>
    <div class="newphone__homebutton_button"></div>
</div>