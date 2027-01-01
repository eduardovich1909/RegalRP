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
    const items=[{id:62,label:'Навигатор'},{id:12,label:'Инвентарь'},{id:9,label:'Взаимодействие'},{id:30,label:'Телефон'}];
    $: bound=items.map(item=>({...item,key:activeKey($keys[item.id],keysName)})).filter(item=>item.key!==null);
</script>
{#if !$charIsPet && $isHelp && !HideHelp && bound.length}
    <div class="regal-hints" in:fly={{x:25,duration:250}} out:fly={{x:25,duration:150}}>
      {#each bound as item (item.id)}<div class="regal-hint" data-bind={item.id}><span class="regal-hint-key">{item.key}</span><span>{item.label}</span></div>{/each}
    </div>
{/if}
<style>
.regal-hints {display:flex;flex-direction:column;align-items:stretch;gap:7px;font-family:'Regal Inter',Inter,Arial,sans-serif;font-size:clamp(10px,.68vw,13px);line-height:1.35;color:#f5f7fa;text-shadow:0 1px 2px #030405;}
.regal-hint {display:grid;grid-template-columns:30px 1fr;align-items:center;gap:8px;min-width:0;white-space:nowrap;}
.regal-hint-key {background:rgba(0,0,0,.60);padding:4px 3px;border:1px solid rgba(255,255,255,.35);border-radius:4px;min-width:30px;text-align:center;font-weight:600;box-sizing:border-box;}
</style>
