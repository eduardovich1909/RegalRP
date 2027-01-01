<script>
    import { translateText } from 'lang';
    import Male from './../images/male.png';
    import Female from './../images/female.png';
    import '@/views/assets/fonts/regal-inter/font.sass';

    export let gender;
    export let name;
    export let surname;
    export let dateReg;
    export let cardNO;
    export let lic;

    const pad = (value) => String(value ?? '').padStart(6, '0');
    // Keep the server-provided positional license interface unchanged.
    const licenseTypes = [
        ['inv-lic-moto', 'Мотоциклы'],
        ['inv-lic-car', 'Автомобили'],
        ['inv-lic-truck', 'Грузовой транспорт'],
        ['inv-lic-boat', 'Водный транспорт'],
        ['inv-lic-helipad', 'Вертолёты'],
        ['inv-lic-drone', 'Воздушный транспорт'],
        ['inv-lic-gun', 'Оружие'],
        ['inv-lic-medical', 'Медицинская лицензия'],
        ['inv-lic-health', 'Медицинская карта'],
    ];
</script>

<section class="regal-passport" id="card" aria-label="Паспорт">
    <header>
        <div><small>SAN ANDREAS</small><h2>Паспорт</h2></div>
        <strong class="rp-number">№ {pad(cardNO)}</strong>
    </header>
    <div class="rp-person">
        <img class="rp-portrait" src={gender === translateText('player', 'Мужской') ? Male : Female} alt="" />
        <dl>
            <div><dt>{translateText('player', 'Имя')}</dt><dd>{name}</dd></div>
            <div><dt>{translateText('player', 'Фамилия')}</dt><dd>{surname}</dd></div>
            <div><dt>{translateText('player', 'Дата прибытия')}</dt><dd>{dateReg}</dd></div>
            <div><dt>{translateText('player', 'Пол')}</dt><dd>{gender}</dd></div>
        </dl>
    </div>
    <footer>
        <span class="rp-label">{translateText('player', 'Лицензии')}</span>
        <div class="rp-licenses">
            {#each licenseTypes as [icon,label],index}
                {@const enabled = lic?.[index] === true || lic?.[index] === 1}
                <span class="rp-license" class:active={enabled} data-passport-license={index} data-active={enabled}
                    aria-label={label + (enabled ? ': есть' : ': отсутствует')} title={label}>
                    <span class={icon} aria-hidden="true"></span>
                </span>
            {/each}
        </div>
    </footer>
</section>

<style>
    .regal-passport {
        box-sizing: border-box; width: clamp(530px,48.855vw,938px);max-width:90vw;
        padding: clamp(20px,1.82vw,35px);background:#202023;color:#f4f4f5;
        border:1px solid #3b3b40;border-radius:clamp(12px,1.04vw,20px);
        font-family:'Regal Inter',Inter,Arial,sans-serif;line-height:1.2;
    }
    header {display:flex;align-items:center;justify-content:space-between;gap:12px;padding-bottom:clamp(13px,1.15vw,22px);border-bottom:1px solid #45454b;}
    header small {display:block;color:#b7b7bd;font-size:clamp(11px,.885vw,17px);font-weight:700;margin-bottom:clamp(5px,.47vw,9px);}
    h2 {margin:0;font-size:clamp(22px,1.77vw,34px);font-weight:700;line-height:1.08;}
    .rp-number {font-size:clamp(15px,1.30vw,25px);white-space:nowrap;}
    .rp-person {display:grid;grid-template-columns:clamp(90px,8.65vw,166px) minmax(0,1fr);gap:clamp(18px,3.43vw,66px);align-items:start;
        padding:clamp(18px,1.56vw,30px) 0 clamp(16px,1.3vw,25px);border-bottom:1px solid #3b3b40;}
    .rp-portrait {width:100%;aspect-ratio:180/220;object-fit:cover;border-radius:clamp(6px,.52vw,10px);display:block;}
    dl {margin:0;display:grid;grid-template-columns:repeat(2,minmax(0,1fr));column-gap:clamp(12px,1.8vw,35px);row-gap:clamp(28px,2.1vw,41px);}
    dt,.rp-label {color:#929297;font-size:clamp(12px,.885vw,17px);font-weight:400;}
    dd {margin:clamp(5px,.52vw,10px) 0 0;font-size:clamp(18px,1.51vw,29px);font-weight:700;overflow-wrap:anywhere;}
    footer {padding-top:clamp(12px,1.04vw,20px);}
    .rp-licenses {display:grid;grid-template-columns:repeat(9,minmax(0,1fr));gap:clamp(5px,1.04vw,20px);margin-top:clamp(8px,.72vw,14px);}
    .rp-license {height:clamp(36px,3.07vw,59px);background:#29292c;color:#66666c;border-radius:clamp(6px,.47vw,9px);display:grid;place-items:center;font-size:clamp(17px,1.61vw,31px);}
    .rp-license.active {color:#f4f4f5;background:#343437;}
    @media (max-width:620px) {
        .rp-person {gap:12px;grid-template-columns:80px minmax(0,1fr);}
        dl {gap:12px;} dd {font-size:15px;}
        .rp-licenses {gap:4px;}
        .rp-license {font-size:14px;height:30px;}
    }
</style>
