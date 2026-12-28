<script>
    import { fly } from 'svelte/transition';
    import { charLVL, charEXP } from 'store/chars'
    import { experiencePercent, experienceRemaining } from 'api/progression.mjs';
    let visible = false;

    let level = -1;
    let progress = 0;

    const GetProgress = (exp) => {
        progress = level !== $charLVL ? 100 : experiencePercent(level, exp);
    }

    window.updateLevel = async () => {
        onInit ();
        visible = true;
        await window.wait(500);
        GetProgress ($charEXP);
        await window.wait(5000);
        visible = false;
        if (level != $charLVL) {
            level = $charLVL;
            progress = 0;
            await window.wait(250);
            window.NewLvl ()
        }
    }

	const onInit = () => {
        if (level === -1) {
            level = $charLVL;
            GetProgress ($charEXP);
        }
    }
</script>
{#if visible}
    <div class="hudevo__level" in:fly={{ y: -50, duration: 500 }} out:fly={{ y: -50, duration: 250 }}>
        <div class="hudevo__level_image">
            <div class="level">{level}</div>
            <div class="newlevel">{level + 1}</div>
        </div>
        <div class="hudevo__notification_subtitle ">Ура! Вы стали опытнее</div>
        <div class="hudevo__notification_title fs-14">
            До следующего уровня осталось {experienceRemaining($charLVL, $charEXP)} EXP
        </div>
    </div>
{/if}