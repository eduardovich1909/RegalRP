<script>
    import mapImage from '../../../hudevo/phonenew/components/map/map2.jpg';
    import zoomIn from '../../art/zoom-in.svg';
    import zoomOut from '../../art/zoom-out.svg';
    import centerIcon from '../../art/map-center.svg';
    export let available=[];
    export let preview={};
    export let selected=0;
    export let onSelect;
    export let locations;
    const project=p=>p&&Number.isFinite(p.x)&&Number.isFinite(p.y)?{x:3756+p.x/1.51821820693,y:5528-p.y/1.51821820693}:null;
    const inMap=p=>p&&p.x>=0&&p.x<=8192&&p.y>=0&&p.y<=8192;
    $: points=available.map(id=>({id,p:project(preview?.[id]),label:preview?.[id]?.label})).filter(x=>inMap(x.p));
    let width=1,height=1,span=4500,center={x:3756,y:5528},lastSelected=-1,showMap=true,drag=null;
    $: aspect=height/Math.max(1,width);
    $: viewHeight=span*aspect;
    $: if(selected!==lastSelected){lastSelected=selected;const p=points.find(p=>p.id===selected)?.p;if(p)center={...p};}
    const clamp=(n,min,max)=>Math.max(min,Math.min(max,n));
    const setZoom=delta=>span=clamp(span*(delta>0?.72:1.39),650,8192);
    const recenter=()=>{const p=points.find(p=>p.id===selected)?.p;if(p){center={...p};span=4500;}};
    const down=e=>{if(e.button!==0||e.target.closest('button'))return;drag={x:e.clientX,y:e.clientY,center:{...center}};e.currentTarget.setPointerCapture(e.pointerId);};
    const move=e=>{if(!drag)return;const ratio=span/Math.max(width,1);center={x:clamp(drag.center.x-(e.clientX-drag.x)*ratio,0,8192),y:clamp(drag.center.y-(e.clientY-drag.y)*ratio,0,8192)};};
    const up=()=>drag=null;
    const mapX=p=>50+(p.x-center.x)*100/span;
    const mapY=p=>50+(p.y-center.y)*100/viewHeight;
</script>
{#if points.length}
    <aside class="regal-spawn-map" aria-label="Карта доступных точек">
        <button type="button" class="regal-spawn-map-toggle" aria-pressed={showMap} on:click={()=>showMap=!showMap}>{showMap?'Скрыть карту':'Показать карту'}</button>
        {#if showMap}
            <div class="regal-spawn-map-viewport" bind:clientWidth={width} bind:clientHeight={height} role="group" aria-label="Карта Лос-Сантоса" on:pointerdown={down} on:pointermove={move} on:pointerup={up} on:pointercancel={up} on:wheel|preventDefault={e=>setZoom(e.deltaY<0?1:-1)}>
                <img class="regal-spawn-map-image" src={mapImage} alt="" draggable="false" style:width={8192*100/span+'%'} style:height={8192*100/viewHeight+'%'} style:left={mapX({x:0})+'%'} style:top={mapY({y:0})+'%'}/>
                {#each points as point (point.id)}
                    {#if mapX(point.p)>2&&mapX(point.p)<98&&mapY(point.p)>3&&mapY(point.p)<97}
                        <button class="regal-spawn-marker" class:active={selected===point.id} type="button" aria-label={locations[point.id].title+' на карте'} aria-pressed={selected===point.id} style:left={mapX(point.p)+'%'} style:top={mapY(point.p)+'%'} on:click={()=>onSelect(point.id)}>
                            {#if selected===point.id}<span>{point.label||locations[point.id].title}</span>{/if}<img src={locations[point.id].icon} alt=""/>
                        </button>
                    {/if}
                {/each}
            </div>
            <div class="regal-spawn-map-controls">
                <button type="button" aria-label="Приблизить карту" on:click={()=>setZoom(1)}><img src={zoomIn} alt=""/></button>
                <button type="button" aria-label="Отдалить карту" on:click={()=>setZoom(-1)}><img src={zoomOut} alt=""/></button>
                <button type="button" aria-label="К выбранной точке" on:click={recenter}><img src={centerIcon} alt=""/></button>
            </div>
        {/if}
    </aside>
{/if}
