<script>
    import LicenseIcon from './license-icon.svelte';
    import { buttonKeyDown, buttonKeyUp } from 'api/keyboard-access.mjs';
    import { experienceThreshold } from 'api/progression.mjs';
    import { translateText } from 'lang';
    import { otherStatsData } from 'store/account';
    import { executeClient } from 'api/rage';
    import { charData, charUUID, charEXP, charLVL, charMoney, charBankMoney, charWanted, charWorkID, passiveXpMilliseconds, passiveXpActive } from 'store/chars';
    import { passiveMinutesRemaining } from 'api/passive-progress.mjs';
    import { combinedBalance, onlineMinutes, financialPeriod, periods } from 'api/regal-character-statistics.mjs';
    import { format } from 'api/formatter';
    import moment from 'moment';
    import fraction from 'json/fraction.js';
    import jobs from 'json/jobs.js';
    import vipinfo from 'json/vipinfo.js';

    export let visible;
    export let selectedTab = 'Основное';
    let showLogin = false;
    let LicId = 0;
    let earnedPeriod='today', spentPeriod='today', onlinePeriod='today';
    $: totalBalance=combinedBalance(cash,bankBalance);
    $: totalEarned=financialPeriod(data,earnedPeriod,'earned');
    $: totalSpent=financialPeriod(data,spentPeriod,'spent');
    $: playedMinutes=onlineMinutes(data,onlinePeriod);
    $: isOther = Boolean($otherStatsData?.Name);
    // Always consume the real game stores, including live bank/cash and XP updates.
    $: data = isOther ? $otherStatsData : $charData;
    $: ready = Number(data?.UUID) > 0 && Boolean(data?.Name) && (isOther || data.UUID === $charUUID);
    $: level = isOther ? Number(data?.LVL) : $charLVL;
    $: experience = isOther ? Number(data?.EXP) : $charEXP;
    $: threshold = experienceThreshold(level);
    $: progress = Math.max(0, Math.min(100, threshold > 0 ? experience * 100 / threshold : 0));
    $: cash = isOther ? data?.Money : $charMoney;
    $: bankBalance = isOther ? data?.BankMoney : $charBankMoney;
    $: wanted = isOther ? data?.Wanted : $charWanted;
    $: work = isOther ? data?.WorkID : $charWorkID;
    $: minutes = isOther ? null : passiveMinutesRemaining($passiveXpMilliseconds);
    $: hasHome = data?.houseId !== null && data?.houseId !== undefined;
    $: hasBusiness = data?.BizId !== null && data?.BizId !== undefined;
    $: licenses = Array.isArray(data?.Licenses) ? data.Licenses : [];
    $: skills = Array.isArray(data?.jobSkillsInfo) ? data.jobSkillsInfo : [];
    $: initials = (data?.Name || '').split(/\s+/).filter(Boolean).slice(0,2).map(s=>s[0].toUpperCase()).join('');
    const bool = value => String(value).toLowerCase() === 'true' || value === 1 || value === '1';
    const valueOrDash = value => value === undefined || value === null || value === '' ? '—' : value;
    const paidHours = (hours,hourly) => hourly === "$0" ? "Не начисляется" : hours == null ? "—" : hours+" ч.";
    const money = value => value === undefined || value === null || !Number.isFinite(Number(value)) ? '—' : '$ ' + format('money', value);
    const date = value => value && moment(value).isValid() ? moment(value).format('DD.MM.YYYY HH:mm') : '—';
    const duration = value => {
        if (value === undefined || value === null || !Number.isFinite(Number(value))) return '—';
        const total = Math.max(0, Math.floor(Number(value))), d=Math.floor(total/1440), h=Math.floor(total%1440/60), m=total%60;
        return [d ? d+' д.' : '', h ? h+' ч.' : '', m+' мин.'].filter(Boolean).join(' ');
    };
    const rank = item => Math.max(0, Math.min(5, Number(item.currentLevel) || 0));
    const skillProgress = item => rank(item) >= 5 ? 100 : Math.max(0, Math.min(100, rank(item) * 20 + (Number(item.nextLevel)>0 ? Math.min(1,Math.max(0,Number(item.current)/Number(item.nextLevel))) * 20 : 0)));
    const LicData = [
        [translateText('player2', 'Лицензия на мотоцикл'), translateText('player2', 'Получить данную лицензию можно в здании автошколы. Полиция может оштрафовать за езду без лицензии.')],
        [translateText('player2', 'Лицензия на легковой транспорт'), translateText('player2', 'Получить данную лицензию можно в здании автошколы. Требуется для работы таксистом, почтальоном и механиком. Полиция может оштрафовать за езду без лицензии.')],
        [translateText('player2', 'Лицензия на грузовой транспорт'), translateText('player2', 'Получить данную лицензию можно в здании автошколы. Требуется для работы инкассатором, дальнобойщиком и водителем автобуса. Полиция может оштрафовать за езду без лицензии.')],
        [translateText('player2', 'Лицензия на водный транспорт'), translateText('player2', 'Получить можно в автошколе. Требуется для аренды водного транспорта.')],
        [translateText('player2', 'Лицензия на вертолёт'), translateText('player2', 'Получить данную лицензию можно в здании автошколы. Требуется для аренды вертолётов. Необходим 20 уровень для приобретения данного вида лицензии.')],
        [translateText('player2', 'Лицензия на самолёт'), translateText('player2', 'Получить данную лицензию можно в здании автошколы. Требуется для аренды самолётов. Необходим 20 уровень персонажа для приобретения данного вида лицензии.')],
        [translateText('player2', 'Лицензия на оружие'), translateText('player2', 'Оформить данную лицензию можно в LSPD, для этого требуется 1 уровень персонажа и мед. карта. Необходима для покупки оружия в специализированных магазинах и для их законного ношения. Подробную информацию об оформлении уточняйте в LSPD.')],
        [translateText('player2', 'Мед. карта'), translateText('player2', 'Оформить мед. карту можно у докторов в EMS, для оформления необходим 1 уровень персонажа. Мед. карта карта требуется для трудоустройства в гос. организации. Подробную информацию об оформлении и стоимости уточняйте в EMS.')],
        [translateText('player2', 'Лицензия парамедика'), translateText('player2', 'Оформить данную лицензию можно в EMS, для этого необходим 10 уровень персонажа. Лиц. парамедика значительно повышает шанс успешного оказания ПМП при использовании аптечки. Подробную информацию об оформлении и стоимости уточняйте в EMS.')],
    ]


    $: accountRows = ready ? [
        ['Логин', data.Login],
        ['Подписка', vipinfo[data.VipLvl] || 'Игрок'],
        ...(Number(data.VipLvl)>0 ? [['Действует до', date(data.VipDate)]] : []),
        ['Предупреждения', data.Warns],
        ...(Number(data.Warns)>0 ? [['Снятие предупреждения',date(data.Unwarn)]] : []),
        ['Дата создания', date(data.CreateDate)]
    ] : [];
    $: profileRows = ready ? [
        ['Имя и фамилия', data.Name],
        ['Статус', bool(data.isAdmin) ? 'Администратор' : 'Игрок'],
        ['Пол', bool(data.Gender) ? 'Мужской' : 'Женский'],
        ['Семейное положение', data.WeddingName || 'Нет'],
        ['Телефон', Number(data.Sim) === -1 ? 'Нет SIM-карты' : data.Sim],
        ['Работа', jobs[work] || 'Безработный'],
        ...(Number(data.FractionID)>0 ? [['Фракция', fraction[data.FractionID]],['Должность',data.FractionLVL]]: []),
        ...(Number(data.OrganizationID)>0 ? [['Организация','#'+data.OrganizationID],['Должность',data.OrganizationLVL]]: []),
        ['ID-карта', '#'+data.UUID],
        ['Номер банковского счёта', data.Bank]
    ] : [];
    $: homeRows = hasHome ? [['Дом','#'+data.houseId],['Класс',data.houseType],['Налоговый счёт',data.houseCash],['Списывается в час',data.houseCopiesHour],['Оплачено на',paidHours(data.housePaid,data.houseCopiesHour)],['Гаражных мест',data.maxcars]] : [];
    $: businessRows = hasBusiness ? [['Бизнес','#'+data.BizId],['Налоговый счёт',data.BizCash],['Списывается в час',data.BizCopiesHour],['Оплачено на',paidHours(data.BizPaid,data.BizCopiesHour)]] : [];
</script>

{#if ready}
    <section class="regal-stats">
        {#if selectedTab !== 'Статистика'}
        <div class="regal-stat-hero">
            <div class="regal-stat-identity">
                <div class="regal-stat-avatar" aria-hidden="true">{initials}</div>
                <div><span class="regal-stat-small">#{data.UUID}</span><h2>{data.Name}</h2><p>{jobs[work] || 'Безработный'} <span>·</span> {vipinfo[data.VipLvl] || 'Игрок'}</p></div>
            </div>
            <div class="regal-stat-progress">
                <div class="regal-stat-progress-top"><span>Уровень <strong>{level}</strong></span><span>{experience} / {threshold} EXP</span></div>
                <div class="regal-stat-progress-track" role="progressbar" aria-label="Прогресс уровня" aria-valuenow={progress} aria-valuemax="100" aria-valuemin="0"><span style:width={progress+'%'}></span></div>
                {#if minutes !== null}<small>До +1 EXP: {minutes} мин.{$passiveXpActive === false ? ' (пауза)' : ''}</small>{/if}
            </div>
        </div>
        {/if}
        {#if selectedTab === 'Основное'}
            <div class="regal-stat-balance-grid">
                <article class="regal-stat-card regal-stat-balance"><div class="regal-stat-label">Наличные</div><strong>{money(cash)}</strong></article>
                <article class="regal-stat-card regal-stat-balance"><div class="regal-stat-label">Банковский счёт</div><strong>{money(bankBalance)}</strong><small>Счёт #{valueOrDash(data.Bank)}</small></article>
                <article class="regal-stat-card regal-stat-balance"><div class="regal-stat-label">Время в игре сегодня</div><strong>{duration(data.TodayTime)}</strong></article>
            </div>
            <div class="graphite-profile-groups">
                <article class="regal-stat-card"><h3>Личные данные</h3><dl class="regal-stat-rows">
                    {#each profileRows as [name,val]}<div><dt>{name}</dt><dd>{valueOrDash(val)}</dd></div>{/each}
                </dl></article>
                <article class="regal-stat-card"><h3>Аккаунт</h3><dl class="regal-stat-rows">
                    {#each accountRows as [name,val]}<div><dt>{name}</dt><dd>
                        {#if name === 'Логин'}<div class="regal-stat-private"><strong>{showLogin ? valueOrDash(val) : '••••••••'}</strong><button type="button" aria-label={showLogin?'Скрыть логин':'Показать логин'} on:click={()=>showLogin=!showLogin}>{showLogin?'Скрыть':'Показать'}</button></div>{:else}{valueOrDash(val)}{/if}
                    </dd></div>{/each}
                </dl></article>
            </div>
            <div class="graphite-property-summary">
                <article class="regal-stat-card"><span class="regal-stat-label">Недвижимость</span><strong>{hasHome ? '#'+data.houseId : 'Нет'}</strong></article>
                <article class="regal-stat-card"><span class="regal-stat-label">Бизнес</span><strong>{hasBusiness ? '#'+data.BizId : 'Нет'}</strong></article>
                {#if hasHome}<article class="regal-stat-card"><span class="regal-stat-label">Гаражных мест</span><strong>{valueOrDash(data.maxcars)}</strong></article>{/if}
            </div>
        {:else if selectedTab === 'Статистика'}
            <div class="regal-stat-overview" aria-label="Статистика персонажа">
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">Баланс</span><strong>{money(totalBalance)}</strong></article>
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">Уровень</span><strong>{valueOrDash(level)}</strong><div class="regal-stat-progress-track" role="progressbar" aria-label="Прогресс уровня" aria-valuenow={progress} aria-valuemax="100" aria-valuemin="0"><span style:width={progress+'%'}></span></div><small>{valueOrDash(experience)} / {threshold || '—'} EXP</small></article>
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">До +1 EXP</span><strong>{minutes===null?'—':minutes+' мин.'}</strong>{#if minutes!==null&&$passiveXpActive===false}<small>Пауза</small>{/if}</article>
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">Заработано</span><strong title={totalEarned===null?'История доходов пока недоступна':undefined}>{money(totalEarned)}</strong><div class="regal-stat-periods" aria-label="Период доходов">{#each periods as [id,label]}<button type="button" aria-pressed={earnedPeriod===id} class:active={earnedPeriod===id} on:click={()=>earnedPeriod=id}>{label}</button>{/each}</div></article>
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">Потрачено</span><strong title={totalSpent===null?'История расходов пока недоступна':undefined}>{money(totalSpent)}</strong><div class="regal-stat-periods" aria-label="Период расходов">{#each periods as [id,label]}<button type="button" aria-pressed={spentPeriod===id} class:active={spentPeriod===id} on:click={()=>spentPeriod=id}>{label}</button>{/each}</div></article>
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">Время в игре</span><strong title={playedMinutes===null?'Данные за этот период недоступны':undefined}>{duration(playedMinutes)}</strong><div class="regal-stat-periods" aria-label="Период игрового времени">{#each periods as [id,label]}<button type="button" aria-pressed={onlinePeriod===id} class:active={onlinePeriod===id} on:click={()=>onlinePeriod=id}>{label}</button>{/each}</div></article>
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">Дата регистрации</span><strong>{data.CreateDate&&moment(data.CreateDate).isValid()?moment(data.CreateDate).format('DD.MM.YYYY'):'—'}</strong></article>
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">Промокод</span><strong title="Связанный с персонажем промокод пока недоступен">—</strong></article>
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">Розыск</span><strong class:regal-stat-alert={Number(wanted)>0}>{wanted==null?'—':Number(wanted)>0?wanted:'Нет'}</strong></article>
                <article class="regal-stat-card regal-stat-metric"><span class="regal-stat-label">Предупреждения</span><strong class:regal-stat-alert={Number(data.Warns)>0}>{valueOrDash(data.Warns)}</strong></article>
            </div>
        {:else if selectedTab === 'Имущество'}
            <div class="regal-stat-grid">
                <article class="regal-stat-card"><h3>Недвижимость</h3>
                    {#if hasHome}<dl class="regal-stat-rows">{#each homeRows as [name,val]}<div><dt>{name}</dt><dd>{valueOrDash(val)}</dd></div>{/each}</dl>
                    {:else}<p class="regal-stat-empty">Нет недвижимости</p>{/if}
                </article>
                <article class="regal-stat-card"><h3>Бизнес</h3>
                    {#if hasBusiness}<dl class="regal-stat-rows">{#each businessRows as [name,val]}<div><dt>{name}</dt><dd>{valueOrDash(val)}</dd></div>{/each}</dl>
                    {:else}<p class="regal-stat-empty">Нет бизнеса</p>{/if}
                </article>
            </div>
        {:else if selectedTab === 'Навыки'}
            <article class="regal-stat-card"><h3>Рабочие навыки</h3>
                {#if skills.length}
                    <div class="regal-stat-skills">{#each skills as skill}
                        <div class="regal-stat-skill"><div><strong>{skill.name}</strong><small>Уровень {rank(skill)} / 5</small></div>
                            <div class="regal-stat-skill-track"><span style:width={skillProgress(skill)+'%'}></span></div>
                            <span>{rank(skill)>=5?'Максимум':valueOrDash(skill.current)+' / '+valueOrDash(skill.nextLevel)}</span>
                        </div>
                    {/each}</div>
                {:else}<p class="regal-stat-empty">Данные навыков не получены.</p>{/if}
            </article>
        {:else if selectedTab === 'Лицензии'}
            <article class="regal-stat-card"><h3>Документы и лицензии</h3>
                <div class="regal-license-grid">
                    {#each LicData as license, index}
                        <button class="regal-license-button" class:active={LicId===index} type="button" on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click={()=>LicId=index}>
                            <span class="regal-license-pictogram" aria-hidden="true"><LicenseIcon {index}/></span>
                            <strong>{license[0]}</strong>
                            <small class:regal-license-valid={bool(licenses[index])}>{bool(licenses[index])?'Получена':'Не получена'}</small>
                        </button>
                    {/each}
                </div>
                <div class="regal-license-description"><strong>{LicData[LicId][0]}</strong><p>{LicData[LicId][1]}</p></div>
            </article>
        {/if}
    </section>
{:else}
    <div class="regal-stat-loading"><strong>Данные персонажа пока недоступны</strong><button class="regal-stat-retry" on:click={() => executeClient("client.gamemenu.profile.retry")}>Повторить</button></div>
{/if}
