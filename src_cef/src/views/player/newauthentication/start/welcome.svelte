<script>
    import {accountLogin} from 'store/account';
    import {serverDateTime} from 'store/server';
    import {TimeFormat} from 'api/moment';
    import playIcon from '../art/play.svg';
    import registerIcon from '../art/register-user.svg';
    import nextIcon from '../art/next.svg';
    import EnterHint from './enter-hint.svelte';
    export let OnSelectViews;
    let enterArmed=false;
    const enter=()=>{if($accountLogin!==-99)OnSelectViews("Authentication");};
    const keyDown=e=>{if(!e.repeat&&e.key==="Enter"&&!(e.target instanceof HTMLElement&&e.target.closest("button,input,[role=button]")))enterArmed=true;};
    const keyUp=e=>{if(e.key==="Enter"){const armed=enterArmed;enterArmed=false;if(armed&&!(e.target instanceof HTMLElement&&e.target.closest("button,input,[role=button]")))enter();}};
</script>
<svelte:window onkeydown={keyDown} onkeyup={keyUp} onblur={()=>enterArmed=false}/>
<main class="regal-figma-stage" aria-label="Меню входа">
    <section class="regal-figma-welcome">
        <h1 class="regal-figma-title">ДОБРО<br/>ПОЖАЛОВАТЬ</h1>
        <div class="regal-welcome-details"><img src={nextIcon} alt="" class="welcome-place-icon"/>Лос-Сантос <span></span> {TimeFormat($serverDateTime,'H:mm')}</div>
        <div class="regal-figma-actions regal-figma-glass">
            <button type="button" class="regal-figma-primary" onclick={enter} disabled={$accountLogin===-99}><img src={playIcon} alt=""/><span>Войти в игру</span><EnterHint/></button>
            <button type="button" class="regal-figma-secondary" onclick={()=>OnSelectViews("Registration")} disabled={$accountLogin===-99}><img src={registerIcon} alt=""/><span>Регистрация</span><img src={nextIcon} alt="" class="regal-action-next"/></button>
        </div>
    </section>
</main>
