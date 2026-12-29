<script>
    import mapImage from '../map/map2.jpg';
    let { position, currentPosition, selected=false, zoom=0.45 } = $props();
    // Existing 8192px REGAL GTA map projection shared by the old phone map.
    const project=p=>p&&Number.isFinite(p.x)&&Number.isFinite(p.y)?{x:3756+p.x/1.51821820693,y:5528-p.y/1.51821820693}:null;
    let point=$derived(project(position));
    let player=$derived(project(currentPosition));
    let valid=$derived(point&&point.x>=0&&point.x<=8192&&point.y>=0&&point.y<=8192);
    let offset=$derived(valid&&player?{x:(player.x-point.x)*zoom,y:(player.y-point.y)*zoom}:null);
</script>
<div class="gps-map-surface" role="img" aria-label={selected?'Карта выбранной точки':'Карта текущего местоположения'}>
    {#if valid}
        <div class="gps-map-image" style:width={8192*zoom+'px'} style:height={8192*zoom+'px'} style:background-image={'url('+mapImage+')'} style:transform={'translate('+(-point.x*zoom)+'px,'+(-point.y*zoom)+'px)'}></div>
        {#if selected&&offset}<span class="gps-map-player" style:left={'calc(50% + '+offset.x+'px)'} style:top={'calc(50% + '+offset.y+'px)'}></span>{/if}
        <div class={["gps-map-center",selected&&"gps-map-target"]} aria-hidden="true">
            {#if selected}
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M12 22s8-7 8-13a8 8 0 1 0-16 0c0 6 8 13 8 13Z"/><circle cx="12" cy="9" r="2.5"/></svg>
            {:else}<span></span>{/if}
        </div>
    {:else}
        <div class="gps-map-missing">{position?'Координаты вне доступной карты':'Геопозиция недоступна'}</div>
    {/if}
</div>
<style>
    .gps-map-surface {position:relative;width:100%;height:100%;overflow:hidden;background:#142028;}
    .gps-map-image {position:absolute;left:50%;top:50%;background-size:100% 100%;background-repeat:no-repeat;filter:grayscale(1) brightness(.9) contrast(1.1);pointer-events:none;}
    .gps-map-center,.gps-map-player {position:absolute;left:50%;top:50%;transform:translate(-50%,-50%);z-index:1;pointer-events:none;}
    .gps-map-center span,.gps-map-player {display:block;width:11px;height:11px;border:2px solid #fff;background:#D6293E;border-radius:50%;box-shadow:0 0 0 4px #d6293e33,0 1px 5px #000;}
    .gps-map-player {background:#fff;box-shadow:0 0 0 3px #ffffff45;}
    .gps-map-target {color:#fff;background:#D6293E;border-radius:50%;width:30px;height:30px;display:grid;place-items:center;box-shadow:0 1px 8px #0009;}
    .gps-map-target svg {width:20px;height:20px;}
    .gps-map-missing {position:absolute;inset:0;display:grid;place-items:center;color:#A7A9B0;font-size:12px;padding:12px;text-align:center;}
</style>
