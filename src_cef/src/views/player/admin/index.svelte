<script>
    import {onDestroy} from 'svelte';
    import {executeClient} from 'api/rage';
    import '@/views/assets/fonts/regal-inter/font.sass';
    import './panel.css';
    export let viewData;
    const tabs=[['players','Игроки','M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8M17 4a4 4 0 0 1 0 7m5 10v-2a4 4 0 0 0-3-3.9'],['vehicles','Транспорт','M5 17H3v-5l2-6a2 2 0 0 1 2-1h10a2 2 0 0 1 2 1l2 6v5h-2M3 12h18M7 17h10M6 15h2m8 0h2M5 20v-3m14 3v-3'],['economy','Экономика','M3 6h18v12H3zM12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6M6 12h.01M18 12h.01'],['world','Мир и фракции','M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0M2 12h20M12 2a16 16 0 0 0 0 20m0-20a16 16 0 0 1 0 20'],['staff','Администрация','M12 2 21 5v6c0 6-4 9-9 11-5-2-9-5-9-11V5l9-3Zm-4 10 3 3 5-6']];
    const labels={
        'player.spectate':'Наблюдать','player.teleportTo':'Телепорт к игроку','player.teleportHere':'Телепорт к себе','player.stats':'Статистика','player.property':'Имущество','player.freeze':'Заморозить','player.unfreeze':'Разморозить','player.mute':'Мут','player.unmute':'Снять мут','player.kick':'Кик','player.jail':'Деморган','player.unjail':'Снять деморган','player.warn':'Варн','player.unwarn':'Снять варн','player.ban':'Бан','player.health':'Здоровье','player.revive':'Реанимировать','player.checkMoney':'Проверить деньги','player.checkWanted':'Розыск','player.checkDim':'Измерение','player.punishmentInfo':'Наказания','player.nameHistory':'История имён',
        'vehicle.repair':'Починить','vehicle.flip':'Перевернуть','vehicle.teleportTo':'К транспорту','vehicle.teleportHere':'К себе','vehicle.respawn':'Возродить','vehicle.deleteAdmin':'Удалить служебный','vehicle.createAdmin':'Создать временный транспорт','vehicle.deleteMine':'Удалить мои служебные',
        'economy.giveCash':'Наличные','economy.giveRB':'RedBucks','economy.giveVIP':'VIP',
        'world.weather':'Погода','world.time':'Время','world.lights':'Освещение','faction.setLeader':'Назначить лидера','faction.removeLeader':'Снять лидера','faction.removeMember':'Исключить из фракции','faction.removeJob':'Снять с работы',
        'admin.grant':'Назначить администратора','admin.revoke':'Снять права администратора','admin.rank':'Изменить уровень','admin.stopSpectate':'Закончить наблюдение','admin.selfHeal':'Восстановить здоровье','admin.toggleGodmode':'Режим бессмертия'
    };
    const checks=['player.stats','player.property','player.spectate','player.teleportTo','player.teleportHere','player.checkMoney','player.checkWanted','player.checkDim','player.punishmentInfo','player.nameHistory'];
    const controls=['player.revive','player.health','player.freeze','player.unfreeze'];
    const penalties=['player.warn','player.mute','player.jail','player.kick','player.ban','player.unwarn','player.unmute','player.unjail'];
    const vehicleActions=['vehicle.flip','vehicle.repair','vehicle.teleportTo','vehicle.teleportHere','vehicle.respawn','vehicle.deleteAdmin'];
    const econActions=['economy.giveCash','economy.giveRB','economy.giveVIP'];
    const worldActions=['world.time','world.weather','world.lights','faction.setLeader','faction.removeLeader','faction.removeMember','faction.removeJob'];
    const adminActions=['admin.rank','admin.revoke','admin.grant'];
    const staffTools=['admin.stopSpectate','admin.selfHeal','admin.toggleGodmode'];
    const fields={
        'player.mute':[['minutes','Минуты','number'],['reason','Причина','text']],
        'player.jail':[['minutes','Минуты','number'],['reason','Причина','text']],
        'player.kick':[['reason','Причина','text']], 'player.warn':[['reason','Причина','text']],
        'player.ban':[['days','Дни','number'],['reason','Причина','text']], 'player.health':[['hp','Здоровье','number']],
        'vehicle.createAdmin':[['model','Модель','text'],['primaryColor','Основной цвет','number'],['secondaryColor','Доп. цвет','number']],
        'economy.giveCash':[['amount','Сумма','number']], 'economy.giveRB':[['amount','Сумма','number']], 'economy.giveVIP':[['rank','Уровень VIP','number'],['days','Дни','number']],
        'world.time':[['hour','Часы','number'],['minute','Минуты','number'],['second','Секунды','number']],
        'world.weather':[['id','Погода','weather']], 'world.lights':[['enabled','Освещение','boolean']],
        'faction.setLeader':[['id','Фракция','faction']], 'admin.rank':[['rank','Новый уровень','number']]
    };
    let snapshot=viewData?.code==='ready'?viewData:null;
    let routedData=viewData;
    $: if(viewData!==routedData){routedData=viewData;snapshot=viewData?.code==='ready'?viewData:null;pending=null;busy=false;blocked=false;resetSelection();}
    let tab='players',query='',selectedKey='',selectedUuid=null, chosen='', values={}, modal=null, busy=false,blocked=false,status='',sequence=0;
    const newid=()=>Date.now().toString(16).padStart(12,'0')+(++sequence).toString(16).padStart(8,'0')+Math.floor(Math.random()*0xffffffffffff).toString(16).padStart(12,'0');
    $: players=snapshot?.players||[];
    $: vehicles=snapshot?.vehicles||[];
    $: staff=snapshot?.staff||[];
    $: table=tab==='vehicles'?vehicles:tab==='staff'?staff:players;
    $: selected=table.find(row=>row.key===selectedKey&&(tab==='vehicles'||row.uuid===selectedUuid));
    $: filtered=table.filter(row=>[row.id,row.uuid,row.name,row.model,row.plate].some(v=>v!==undefined&&String(v).toLowerCase().includes(query.trim().toLowerCase())));
    $: globalCaps=snapshot?.actions||[];
    $: rowCaps=selected?.actions||[];
    $: availableEconomy=econActions.filter(id=>players.some(row=>row.actions?.includes(id)));
    $: availableWorld=worldActions.filter(id=>globalCaps.includes(id)||players.some(row=>row.actions?.includes(id)));
    $: heading=tabs.find(t=>t[0]===tab)?.[1]||'Админ-панель';
    const permitted=(id,row=null)=>Boolean(!blocked&&snapshot?.scope&&(row?row.actions?.includes(id):snapshot.actions?.includes(id)));
    function resetSelection(){selectedKey='';selectedUuid=null;chosen='';values={};modal=null;status='';}
    function changeTab(next){if(busy)return;tab=next;query='';resetSelection();}
    function selectRow(row){if(busy)return;selectedKey=row.key;selectedUuid=row.uuid??null;modal=null;values={};status='';}
    function choose(id,row=null){
        if(busy||!permitted(id,row))return;
        chosen=id;values={};modal=null;status='';
        if(!(fields[id]?.length))start(id,row);
    }
    function args(id){
        const result={};
        for(const [key,_,type] of fields[id]||[]){
            const val=values[key];
            if(type==='boolean'){if(val!=='true'&&val!=='false')return null;result[key]=val==='true';}
            else if(type==='number'||type==='weather'||type==='faction'){
                if(val===undefined||String(val).trim()===''||!Number.isSafeInteger(Number(val))||Number(val)<0)return null;
                result[key]=Number(val);
            }else {if(typeof val!=='string'||!val.trim()||val.length>150)return null;result[key]=val.trim();}
        }
        return result;
    }
    let pending=null;
    function send(intent,confirmationToken=''){
        if(!snapshot||busy)return;
        busy=true;const request=newid();pending={...intent,request,scope:snapshot.scope};status='';
        executeClient('client.regal.admin.submit',request,pending.scope,intent.actionId,intent.targetKey,intent.argsJson,confirmationToken);
    }
    function start(id,row=null){
        if(busy||!permitted(id,row))return;
        const data=args(id);if(!data){status='Заполните все поля корректно.';return;}
        modal=null;send({actionId:id,targetKey:row?.key||'',argsJson:JSON.stringify(data),name:row?.name||row?.model||''});
    }
    function automatic(id){
        if(!permitted(id)||busy)return;
        const data=id==='world.time'?{hour:-1,minute:-1,second:-1}:{id:-1};
        send({actionId:id,targetKey:'',argsJson:JSON.stringify(data),name:''});
    }
    function confirm(){
        if(!modal||busy||!snapshot||modal.scope!==snapshot.scope)return;
        const quote=modal;modal=null;send(quote,quote.confirmationToken);
    }
    const onSnapshot=json=>{
        let next;try{next=JSON.parse(json);}catch{return;}
        if(next?.code!=='ready'||next.actor?.uuid!==snapshot?.actor?.uuid){snapshot=null;busy=false;pending=null;resetSelection();return;}
        snapshot=next;busy=false;blocked=false;pending=null;resetSelection();
    };
    const onResult=json=>{
        let res;try{res=JSON.parse(json);}catch{return;}
        if(!pending||res.request!==pending.request||res.scope!==pending.scope||res.actionId!==pending.actionId)return;
        const intent=pending;pending=null;busy=false;
        status=typeof res.message==='string'?res.message:'';
        if(res.requiresRefresh===true)blocked=true;
        if(res.code==='confirmation'&&typeof res.confirmationToken==='string'&&res.confirmationToken){
            modal={...intent,confirmationToken:res.confirmationToken,message:status};status='';
        }
        if(res.code==='dispatched'){chosen='';values={};}
    };
    const onRefreshError=json=>{busy=false;blocked=true;try{status=JSON.parse(json).message;}catch{status='Обновите список.';}};
    window.regalAdminSnapshot=onSnapshot;window.regalAdminResult=onResult;window.regalAdminRefreshError=onRefreshError;
    function close(){pending=null;modal=null;busy=false;executeClient('client.regal.admin.close',snapshot?.scope||'');}
    function refresh(){if(!busy){modal=null;pending=null;resetSelection();busy=true;executeClient('client.regal.admin.refresh');}}
    onDestroy(()=>{if(window.regalAdminSnapshot===onSnapshot)delete window.regalAdminSnapshot;if(window.regalAdminResult===onResult)delete window.regalAdminResult;if(window.regalAdminRefreshError===onRefreshError)delete window.regalAdminRefreshError;executeClient('client.regal.admin.closed',snapshot?.scope||'');snapshot=null;pending=null;modal=null;});
    const shown=v=>v===undefined||v===null?'—':String(v);
    const dangerous=id=>['player.kick','player.ban','player.jail','vehicle.deleteAdmin','vehicle.deleteMine','admin.revoke'].includes(id);
</script>

{#snippet buttons(ids,row)}
    <div class="admin-actions">
        {#each ids.filter(id=>permitted(id,row)) as id}
            <button type="button" class:danger={dangerous(id)} disabled={busy} onclick={()=>choose(id,row)}>{labels[id]}</button>
        {/each}
    </div>
{/snippet}
{#snippet form(id,row)}
    {#if id && permitted(id,row)}
        <div class="admin-form">
            <h3>{labels[id]}</h3>
            {#each fields[id]||[] as [key,label,type]}
                <label>{label}
                    {#if type==='weather'||type==='faction'}
                        <select bind:value={values[key]}><option value="" disabled>Выберите</option>{#each (type==='weather'?snapshot.weather||[]:snapshot.factions||[]) as option}<option value={String(option.id)}>{option.name}</option>{/each}</select>
                    {:else if type==='boolean'}
                        <select bind:value={values[key]}><option value="" disabled>Выберите</option><option value="true">Включить</option><option value="false">Выключить</option></select>
                    {:else}
                        <input type={type} min={type==='number'?0:undefined} maxlength={type==='text'?150:undefined} bind:value={values[key]} />
                    {/if}
                </label>
            {/each}
            <button type="button" class="admin-primary" disabled={busy} onclick={()=>start(id,row)}>Продолжить</button>
            {#if id==='world.time'||id==='world.weather'}<button type="button" class="admin-secondary-action" disabled={busy} onclick={()=>automatic(id)}>Вернуть автоматическое {id==='world.time'?'время':'состояние погоды'}</button>{/if}
        </div>
    {/if}
{/snippet}
{#snippet actorPicker(id)}
    <label>Игрок<select value={selectedKey} onchange={event=>{const row=players.find(p=>p.key===event.currentTarget.value);if(row)selectRow(row);}}>
        <option value="">Выберите игрока</option>
        {#each players.filter(row=>row.actions?.includes(id)) as row}<option value={row.key}>{row.name} · ID {row.id}</option>{/each}
    </select></label>
{/snippet}

{#if snapshot?.code==='ready' && snapshot.actor?.rank>0}
<section class="regal-admin-overlay" aria-label="Административная панель">
    <div class="regal-admin-panel">
        <aside class="admin-sidebar">
            <h2>Админ-панель</h2>
            <nav>{#each tabs as [id,title,icon]}<button type="button" class:active={tab===id} disabled={busy} onclick={()=>changeTab(id)}><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d={icon}/></svg>{title}</button>{/each}</nav>
            <footer><span>{snapshot.actor.name}</span><strong>Администратор {snapshot.actor.rank}</strong></footer>
        </aside>
        <main class="admin-main">
            <header><h1>{heading}</h1><div><button type="button" disabled={busy} onclick={refresh}>Обновить</button><button type="button" onclick={close}><kbd>ESC</kbd> Закрыть</button></div></header>
            {#if status}<div class="admin-status" role="status">{status}</div>{/if}
            <div class="admin-columns">
                <div class="admin-box admin-list">
                    {#if ['players','vehicles','staff'].includes(tab)}
                        <div class="admin-search"><input placeholder={tab==='vehicles'?'Поиск по ID, модели или номеру':'Поиск по ID или имени'} bind:value={query}/><small>{table.length}{tab==='vehicles'?' авто':' онлайн'}</small></div>
                        {#if (tab==='vehicles'&&snapshot.partialVehicles)||(tab!=='vehicles'&&snapshot.partialPlayers)}<p class="admin-empty">Показана часть доступного списка.</p>{/if}
                        <div class="admin-row admin-table-head"><span>ID</span><span>{tab==='vehicles'?'Модель':'Имя'}</span><span>{tab==='vehicles'?'Номер':tab==='staff'?'Ранг':'Ур.'}</span></div>
                        {#each filtered as row (row.key)}
                            <button type="button" class="admin-row" class:selected={selectedKey===row.key&&(tab==='vehicles'||selectedUuid===row.uuid)} disabled={busy} onclick={()=>selectRow(row)}>
                                <span>{row.id}</span><span>{#if tab!=='vehicles'}<i></i>{/if}{row.name||row.model}{#if tab==='vehicles' && row.access}<small>{row.access}</small>{/if}</span><span>{tab==='vehicles'?shown(row.plate):tab==='staff'?shown(row.adminLevel):shown(row.level)}</span>
                            </button>
                        {:else}<p class="admin-empty">Нет доступных записей.</p>{/each}
                        {#if tab==='staff' && players.some(row=>row.actions?.includes('admin.grant'))}
                            <div class="admin-secondary"><h3>Назначить администратора</h3>{@render actorPicker('admin.grant')}<button type="button" class="admin-primary" disabled={busy||!players.find(row=>row.key===selectedKey)?.actions?.includes('admin.grant')} onclick={()=>start('admin.grant',players.find(row=>row.key===selectedKey))}>Назначить администратора</button></div>
                        {/if}
                    {:else}
                        <h3>{tab==='economy'?'Выдача игроку':'Действия'}</h3>
                        {#each (tab==='economy'?availableEconomy:availableWorld) as id}
                            <button type="button" class="admin-choice" class:selected={chosen===id} disabled={busy} onclick={()=>{chosen=id;values={};modal=null;status='';selectedKey='';selectedUuid=null;}}>{labels[id]} <span>›</span></button>
                        {:else}<p class="admin-empty">Нет доступных операций.</p>{/each}
                    {/if}
                </div>
                <div class="admin-box admin-detail">
                    {#if tab==='players'&&selected}
                        <h2>{selected.name}</h2><div class="admin-online"><i></i> Онлайн</div>
                        <div class="admin-metrics"><div>ID<strong>{selected.id}</strong></div><div>Static<strong>{shown(selected.uuid)}</strong></div><div>Уровень<strong>{shown(selected.level)}</strong></div>{#if selected.dimension!==undefined&&selected.dimension!==null}<div>Измерение<strong>{selected.dimension}</strong></div>{/if}</div>
                        {#if checks.some(id=>rowCaps.includes(id))}<div class="admin-group"><h3>Проверка игрока</h3>{@render buttons(checks,selected)}</div>{/if}
                        {#if controls.some(id=>rowCaps.includes(id))}<div class="admin-group"><h3>Управление</h3>{@render buttons(controls,selected)}</div>{/if}
                        {#if penalties.some(id=>rowCaps.includes(id))}<div class="admin-group"><h3>Наказания</h3>{@render buttons(penalties,selected)}</div>{/if}
                        {#if chosen&&fields[chosen]?.length}{@render form(chosen,selected)}{/if}
                    {:else if tab==='vehicles'}
                        {#if selected}<h2>{selected.model}</h2><div class="admin-metrics"><div>ID<strong>{selected.id}</strong></div><div>Номер<strong>{shown(selected.plate)}</strong></div>{#if selected.dimension!==undefined&&selected.dimension!==null}<div>Измерение<strong>{selected.dimension}</strong></div>{/if}</div><div class="admin-group"><h3>Действия</h3>{@render buttons(vehicleActions,selected)}</div>{:else}<p class="admin-empty">Выберите транспорт.</p>{/if}
                        {#if globalCaps.includes('vehicle.createAdmin')}<div class="admin-group"><h3>Создать служебный автомобиль</h3>{@render form('vehicle.createAdmin',null)}</div>{/if}
                        {#if globalCaps.includes('vehicle.deleteMine')}<div class="admin-group"><h3>Служебный транспорт</h3>{@render buttons(['vehicle.deleteMine'],null)}</div>{/if}
                    {:else if tab==='economy'&&chosen}
                        <h2>{labels[chosen]}</h2>{@render actorPicker(chosen)}
                        {@render form(chosen,selected)}
                        {#if selected}<div class="admin-group"><h3>Проверка</h3>{@render buttons(['player.checkMoney','player.property'],selected)}</div>{/if}
                    {:else if tab==='world'&&chosen}
                        <h2>{labels[chosen]}</h2>
                        {#if chosen.startsWith('faction.')}{@render actorPicker(chosen)}{@render form(chosen,selected)}{:else}{@render form(chosen,null)}{/if}
                    {:else if tab==='staff'}
                        {#if selected}<h2>{selected.name}</h2><div class="admin-metrics"><div>ID<strong>{selected.id}</strong></div><div>Уровень доступа<strong>{shown(selected.adminLevel)}</strong></div><div>Статус<strong>Онлайн</strong></div></div>
                            <div class="admin-group"><h3>Права</h3>{@render buttons(adminActions,selected)}{#if chosen&&fields[chosen]?.length}{@render form(chosen,selected)}{/if}</div>
                        {:else}<p class="admin-empty">Выберите администратора.</p>{/if}
                        {#if staffTools.some(id=>globalCaps.includes(id))}<div class="admin-group"><h3>Инструменты</h3>{@render buttons(staffTools,null)}</div>{/if}
                    {:else}<p class="admin-empty">Выберите запись или действие.</p>{/if}
                </div>
            </div>
        </main>
    </div>
    {#if modal}
        <div class="admin-modal-shade"><div class="admin-modal" role="dialog" aria-modal="true" aria-label="Подтверждение действия">
            <h2>Подтвердить действие</h2><strong>{labels[modal.actionId]} {modal.name?'· '+modal.name:''}</strong><p>{modal.message}</p>
            <div><button type="button" onclick={()=>modal=null}>Отмена</button><button type="button" class="admin-primary" onclick={confirm}>Подтвердить</button></div>
        </div></div>
    {/if}
</section>
{/if}
