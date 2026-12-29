<script>
    import { charIsPet } from 'store/chars';
    import { fly } from 'svelte/transition';
    import { isHelp } from 'store/hud';
    import keys from 'store/keys';
    import keysName from 'json/keys.js';
    import { activeKey } from 'api/hud-chat-layout.mjs';
    import '@/views/assets/fonts/regal-inter/font.sass';
    let isHint=false;window.hudStore.isHint=value=>isHint=value;
    let HideHelp=false;window.hudStore.HideHelp=value=>HideHelp=value;
    // These indexes are the existing real RAGE client binder actions, not Majestic defaults.
    const items=[{id:62,label:'Навигатор'},{id:12,label:'Инвентарь'},{id:31,label:'Взаимодействие'},{id:30,label:'Телефон'},{id:8,label:'Анимации'},{id:27,label:'Скрыть HUD'}];
    $: bound=items.map(item=>({...item,key:activeKey($keys[item.id],keysName)})).filter(item=>item.key!==null);
</script>
{#if !$charIsPet && $isHelp && !HideHelp && bound.length}
    <div class="regal-hints" in:fly={{x:25,duration:250}} out:fly={{x:25,duration:150}}>
      {#each bound as item (item.id)}<div class="regal-hint" data-bind={item.id}><span class="regal-hint-key">{item.key}</span><span>{item.label}</span></div>{/each}
    </div>
{/if}
<style>
.regal-hints {display:flex;flex-direction:column;align-items:flex-end;gap:4px;font-family:'Regal Inter',Inter,Arial,sans-serif;font-size:clamp(10px,.68vw,13px);line-height:1.35;color:#f5f7fa;text-shadow:0 1px 2px #030405;}
.regal-hint {display:flex;align-items:center;gap:6px;min-width:0;white-space:nowrap;}
.regal-hint-key {background:rgba(3,4,5,.45);padding:1px 6px;border-radius:3px;min-width:20px;text-align:center;font-weight:600;box-sizing:border-box;}
</style>
