from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
def read(p): return (root/p).read_text(encoding='utf-8-sig')
rob=read('dotnet/resources/NeptuneEvo/Core/Robbery.cs')
market=rob[rob.index('[RemoteEvent("server.sm.black")]'):rob.index('[Interaction(ColShapeEnums.SaluteShop)]')]
assert 'Wallet.Change' not in market and 'AddNewItem' not in market and 'UpdateReward' not in market and 'openDialog' not in market, 'stale black shop purchase still changes account or items'
assert 'client.sm.openBlack' not in rob and 'client.sm.openBagRedemption' in rob
assert 'VirtualBagRedemption.OpenMenu(player)' in rob and 'string.IsNullOrEmpty(token)' in rob
main=read('dotnet/resources/NeptuneEvo/Main.cs')
old=main[main.index('case "CONFIRM_BUY_BODYARMOUR":'):main.index('case "CONFIRM_BUY_ORGBODYARMOUR":')]
assert re.fullmatch(r'case "CONFIRM_BUY_BODYARMOUR":\s*(?://[^\n]*\n\s*)?return;\s*',old), 'stale black shop armor confirm still crafts'
assert 'Organizations.Manager.CraftBodyArmor(player)' in main
assert 'buyMavr(' not in rob and 'Caleb Baker' not in rob
manager=read('dotnet/resources/NeptuneEvo/Fractions/Manager.cs')
catalog=manager[manager.index('public static Dictionary<int, FracMatsData> FractionDataMats'):manager.index('//Для фракций',manager.index('public static Dictionary<int, FracMatsData> FractionDataMats'))]
assert [int(x) for x in re.findall(r'\{\s*(\d+),\s*new FracMatsData',catalog)]==[0]
economy=read('dotnet/resources/NeptuneEvo/Core/Economy.cs')
assert not re.search(r'Manager\.FractionDataMats\[(1|2|3|4|5|6|69|78|79|80|81)\]',economy)
tent=read('dotnet/resources/NeptuneEvo/Inventory/Tent/Repository.cs')
assert 'if (data.isBlack)' in tent and 'PositionGps[1]' not in tent
assert 'Main.CreateBlip(new Main.BlipData(565' in tent and 'AddItemWarehouse(player, Item, 10000)' in tent
assert 'Черный рынок' not in read('dotnet/resources/NeptuneEvo/Players/Phone/Gps/Repository.cs')
assert 'Черный рынок' not in read('src_cef/src/views/player/hudevo/phonenew/stores.js')
assert 'Черный рынок' not in read('dotnet/resources/NeptuneEvo/Organizations/FamilyZones/Repository.cs')
assert '{36, new FamilyZoneData(36,' in read('dotnet/resources/NeptuneEvo/Organizations/FamilyZones/Repository.cs')
assert 'Чёрный рынок' not in read('src_cef/src/views/fractions/war/map/index.svelte')
assert 'ReconcileRetiredBlackMarketMission' in read('dotnet/resources/NeptuneEvo/Character/Load/Repository.cs')
assert 'RetiredBlackMarketMission.IsRetired' in read('dotnet/resources/NeptuneEvo/BattlePass/Repository.cs')
assert 'UpdateReward(p,153)' not in read('dotnet/resources/NeptuneEvo/Core/VirtualBagRedemption.cs')
print('Black market purchase and armor callback retired, virtual cash bag settlement preserved, black stalls and navigation removed, territory and legal catalog retained')
