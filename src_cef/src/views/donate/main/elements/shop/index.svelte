<script>
    import CurrencyIcon from 'components/CurrencyIcon.svelte';
    import {format} from 'api/formatter';
    import {validate} from 'api/validation';
    import Conversion from './img/conversion.svg';
    import Name from './img/p_1.svg';
    import Appearance from './img/p_2.svg';
    import Warn from './img/p_3.svg';
    import Sim from '../../assets/images/sim.png';
    import Plate from '../../assets/images/number.png';
    export let SetPopup;
    let filter='all',first='',last='';
    const services=[
        {group:'basic',name:'Конвертация',img:Conversion,popup:'PopupChange',action:'Конвертировать'},
        {group:'character',id:0,name:'Сменить имя',img:Name,price:800,text:'Позволяет один раз сменить имя персонажа. Инвентарь и статистика сохраняются.'},
        {group:'character',id:1,name:'Сменить внешность',img:Appearance,price:1000,text:'Редактор внешности персонажа. Инвентарь и татуировки сохраняются.'},
        {group:'character',id:2,name:'Снятие варна',img:Warn,price:1000,text:'Снимает одно предупреждение от администрации.'},
        {group:'character',id:3,name:'Покупка номера',img:Plate,popup:'PopupNomer',action:'Выбрать номер'},
        {group:'character',id:4,name:'Покупка SIM',img:Sim,popup:'PopupSim',action:'Выбрать номер'}
    ];
    $: shown=services.filter(item=>filter==='all'||item.group===filter);
    function open(item){
        if(item.popup){SetPopup(item.popup);return;}
        if(item.id===0){
            for(const [kind,value] of [['name',first],['surname',last]]){
                const check=validate(kind,value);if(!check.valid){window.notificationAdd(4,9,check.text,3000);return;}
            }
            const name=first+'_'+last;SetPopup('PopupPPopup',{...item,isName:name,text:'Сменить имя на '+name+'?'});return;
        }
        SetPopup('PopupPPopup',item);
    }
</script>
<section id="newdonate__shop" class="regal-service-shop">
    <nav class="regal-service-filters" aria-label="Фильтры услуг">
        {#each [['all','Все'],['basic','Основное'],['character','Персонаж']] as [id,label]}
            <button type="button" class:active={filter===id} onclick={()=>filter=id}>{label}</button>
        {/each}
    </nav>
    <div class="regal-service-grid">
        {#each shown as item (item.name)}
            <article class="regal-service-card">
                <img src={item.img} alt="" draggable="false"/>
                <div class="regal-service-info">
                    <strong>{item.name}</strong>
                    {#if item.id===0}<div class="regal-service-name"><input aria-label="Имя" placeholder="Имя" bind:value={first}/><input aria-label="Фамилия" placeholder="Фамилия" bind:value={last}/></div>{/if}
                    <button type="button" onclick={()=>open(item)}>{#if item.action==null}<CurrencyIcon size="1.05em"/> {/if}{item.action??`${format("money",item.price)} RC`}</button>
                </div>
            </article>
        {/each}
    </div>
</section>
<style>
.regal-service-shop{display:block!important;width:100%;height:auto!important}
.regal-service-filters{display:flex;gap:8px;margin-bottom:16px}.regal-service-filters button{font:inherit;background:#18181b;border:1px solid #36363b;color:#b8b8bd;padding:8px 14px;border-radius:5px;cursor:pointer}.regal-service-filters button.active{color:#fff;border-color:#e4e4e7;background:#303034}
.regal-service-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:12px}
.regal-service-card{display:flex;min-width:0;height:160px;align-items:center;padding:14px;gap:14px;background:#19191c;border:1px solid #3a3a3e;border-radius:8px;box-sizing:border-box}
.regal-service-card img{width:clamp(56px,5vw,92px);height:90px;object-fit:contain;flex:none}
.regal-service-info{display:flex;flex-direction:column;justify-content:space-between;align-items:flex-start;gap:10px;min-width:0;height:100%;flex:1}
.regal-service-info strong{font:650 clamp(14px,1.05vw,18px)/1.25 'Regal Inter',Inter,sans-serif}
.regal-service-info button{font:650 13px/1.2 'Regal Inter',Inter,sans-serif;color:#151518;background:#ededee;border:0;border-radius:5px;min-height:34px;padding:7px 10px;cursor:pointer;width:100%;white-space:normal}
.regal-service-name{display:grid;gap:4px;width:100%}.regal-service-name input{border:1px solid #4a4a4e;background:#111113;border-radius:4px;color:#fff;font:inherit;min-width:0;width:100%;box-sizing:border-box;padding:5px 7px}
@media(max-width:1400px){.regal-service-grid{grid-template-columns:repeat(2,minmax(0,1fr))}}
</style>
