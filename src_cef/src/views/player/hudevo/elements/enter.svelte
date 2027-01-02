<script>
    import { translateText } from 'lang'
    import keys from 'store/keys'
    import keysName from 'json/keys.js'

    const InfoData = {
        Warehouse: translateText('player2', 'Открыть склад'),
        DriveSchool: translateText('player2', 'Открыть меню автошколы'),
        RentCar: translateText('player2', 'Открыть меню аренды'),
        PublicParkingService: 'Автосервис парковки',
        Festive: translateText('player2', 'Открыть обмен Coin'),
        SaluteShop: translateText('player2', 'Открыть магазин фейерверков'),
        BlackMarket: translateText('player2', 'Открыть чёрный рынок'),
        TankRoyale: translateText('player2', 'Регистрация Tank Royale'),
        Casino: translateText('player2', 'двери в казино'),
        Atm: translateText('player2', 'Открыть меню банкомата'),
        Electrician: translateText('player2', 'Переодеться'),
        Repair: translateText('player2', 'Ремонтировать транспорт'),
        SeatingArrangements: translateText('player2', 'Взаимодействовать'),
        BuyPoints: translateText('player2', 'Купить алкоголь'),
        EnterGarage: translateText('player2', 'Войти в гараж'),
        ExitGarage: translateText('player2', 'Выйти из гаража'),
        EnterHouse: [
            {
                text: translateText('player2', 'Войти в дом'),
                key: 9
            },
            {
                text: translateText('player2', 'Открыть/закрыть дом'),
                key: 39
            }
        ],
        ExitHouse: translateText('player2', 'Выйти из дома'),
        HealkitHouse: translateText('player2', 'Использовать аптечку'),
        EnterHotel: translateText('player2', 'Войти в отель'),
        ExitHotel: translateText('player2', 'Выйти из отеля'),
        CarRentHotel: translateText('player2', 'Арендовать скутер'),
        FractionCityhallBeginWorkDay: translateText('player2', 'Раздевалка CityHall'),
        FractionCityhallGunMenu: translateText('player2', 'Оружейный склад CityHall'),
        JobGoPosta: translateText('player2', 'Начать работу почтальона'),
        JobGoPostaCar: translateText('player2', 'Взять рабочий транспорт'),
        TakeMoney: translateText('player2', 'Взять мешок с деньгами'),
        ChangeAutoNumber: translateText('player2', 'Открыть меню смены номеров'),
        ElectionPoint: translateText('player2', 'Открыть меню выборов'),
        Bear: translateText('player2', 'Нажмите чтобы поднять мишку'),

        BoatFix: translateText('player2', 'Нажмите чтобы починить лодку'),

        buyMetro: translateText('player2', 'Купить билет'),
        exitMetro: translateText('player2', 'Для выхода'),
        Seating: translateText('player2', 'Чтобы сесть'),
        SeatingUp: translateText('player2', 'Встать'),
    }

    let visible = false;
    window.hudEnter = (text) => {
        if (text === -1)
            visible = false;
        else
            visible = InfoData[text] ? InfoData[text] : translateText('player2', 'Нажмите для взаимодействия');
    }
</script>
{#if visible}
    <div class="regal-interaction-stack">
        {#each (typeof visible === 'string' ? [{text:visible,key:9}] : visible) as item}
            <div class="regal-interaction-card">
                <span>{item.text}</span>
                <kbd>{keysName[$keys[item.key]]}</kbd>
            </div>
        {/each}
    </div>
{/if}
<style>
.regal-interaction-stack {display:flex;flex-direction:column;align-items:flex-start;gap:5px;margin-bottom:8px;pointer-events:none;}
.regal-interaction-card {display:flex;align-items:center;justify-content:space-between;gap:14px;max-width:min(400px,38vw);padding:8px 10px 8px 13px;background:rgba(12,12,14,.89);border:1px solid rgba(255,255,255,.08);border-radius:8px;box-sizing:border-box;color:#fff;font:700 clamp(11px,.8vw,15px)/1.35 'Regal Inter',Inter,sans-serif;}
.regal-interaction-card span {min-width:0;overflow-wrap:anywhere;}
.regal-interaction-card kbd {flex:none;min-width:24px;height:24px;padding:0 5px;display:flex;align-items:center;justify-content:center;background:#fff;color:#151517;border-radius:4px;font:700 13px/1 'Regal Inter',Inter,sans-serif;box-sizing:border-box;}
</style>
