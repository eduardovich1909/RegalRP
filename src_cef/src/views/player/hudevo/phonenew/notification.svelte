<script>
    import '@/views/assets/fonts/regal-inter/font.sass';
    let {phoneNotification}=$props();
</script>
<article class="newphone__notification regal-notification" aria-live="polite">
    <header>
        {#if phoneNotification.Avatar}
            <img class="avatar" alt="" src={window.regalAssets.image(phoneNotification.Avatar)}/>
        {:else}
            <span class="avatar initials">{phoneNotification.Name.slice(0,1).toUpperCase()}</span>
        {/if}
        <div class="identity"><strong>{phoneNotification.Name}</strong><small>{phoneNotification.IsSystem?'Системное сообщение':String(phoneNotification.Number)}</small></div>
        <span class="recency">сейчас</span>
    </header>
    <div class="body">{phoneNotification.Text}</div>
</article>
<style lang="scss">
    :global(#newphone) .regal-notification {pointer-events:none;color:#f4f4f6;background:rgba(25,27,32,.96);border:1px solid rgba(255,255,255,.13);box-shadow:0 6px 24px #0005;font-family:Inter,Arial,sans-serif;top:calc(60 / 1080 * 100vh);width:calc(284 / 1080 * 100vh);border-radius:calc(14 / 1080 * 100vh);padding:calc(11 / 1080 * 100vh);}
    header{display:flex;align-items:center;gap:calc(10 / 1080 * 100vh);}
    .avatar{width:calc(30 / 1080 * 100vh);height:calc(30 / 1080 * 100vh);object-fit:contain;flex:none;border-radius:calc(8 / 1080 * 100vh);background:#33363d;}
    .initials{display:grid;place-items:center;font-size:calc(14 / 1080 * 100vh);font-weight:600;background:#D6293E;}
    .identity {display:flex;flex-direction:column;min-width:0;gap:2px;flex:1;}
    .identity strong{font-size:calc(13 / 1080 * 100vh);overflow:hidden;text-overflow:ellipsis;white-space:nowrap;line-height:1.2}
    .identity small,.recency{font-size:calc(10 / 1080 * 100vh);color:#abafb9;line-height:1.25;}
    .recency{white-space:nowrap;align-self:flex-start;}
    .body {font-size:calc(12 / 1080 * 100vh);font-weight:500;line-height:1.4;margin-top:calc(8 / 1080 * 100vh);white-space:pre-wrap;overflow-wrap:anywhere;max-height:calc(82 / 1080 * 100vh);overflow:hidden;}
</style>
