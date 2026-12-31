<script>
    import { addListernEvent } from 'api/functions';
    import { fly } from 'svelte/transition';

    import { getTimeFromMinsText } from "@/views/player/menu/elements/rewardslist/elements/data";

    let award = {}
    let visible = false;
    addListernEvent ("hud.award", (_visible, _award) => {
        if (_visible) {
            award = JSON.parse(_award)
        }
        visible = _visible;
    });


</script>
{#if visible}
    <div class="hudevo__weekprise" in:fly={{ y: 200, duration: 500 }} out:fly={{ y: -200, duration: 250 }}>
        <div class="hudevo__weekprise_prise">
            <div class="hudevo__weekprise_image"><svg viewBox="0 0 24 24" width="100%" height="100%" fill="none" stroke="white" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4.5 11h15v9h-15zM3 7h18v4H3zm9 0v13M12 7c-2.8 0-5.5-.3-5.5-2.4A2.4 2.4 0 0 1 9 2.3c1.8 0 3 2.2 3 4.7Zm0 0c2.8 0 5.5-.3 5.5-2.4A2.4 2.4 0 0 0 15 2.3c-1.8 0-3 2.2-3 4.7Z"/></svg></div>
        </div>
        <div class="hudevo__weekprise_sprite"></div>
        <div class="box-column">
            <div class="hudevo__notification_subtitle w-228">Отыграй 70 часов за неделю</div>
            <div class="hudevo__notification_title w-228" >
                И ПОЛУЧИ ПРИЗ
            </div>
            <div class="hudevo__notification_text w-228">
                Сюрприз
            </div>
            <div class="align-right">Ещё {getTimeFromMinsText (award.time)}</div>
        </div>
    </div>
{/if}