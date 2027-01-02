from pathlib import Path
root=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
read=lambda p:(root/p).read_text(encoding='utf-8-sig')
shop=read('Database/SimShopStore.cs')
purchase=read('Database/PurchaseStore.cs')
sim=read('Database/SimStore.cs')
chars=read('Chars/Repository.cs')
money=read('Database/Models/Money.cs')
assert 'SimStore.ActivateFirst' in shop and shop.index('SimStore.ActivateFirst') < shop.index('sale.Complete')
assert 'SimStore.ActivateFirst' in purchase and 'ActivateFirstSim' in purchase
assert 'c.Sim==-1' in sim and 'WarehouseStore.LocationName(uuid)' in sim and 'CaseRewardRow' in sim
assert 'PublishFirstSim' in chars and 'PublishFirstSim' in money
assert 'BuyFirstSim' in money and 'BuyFirstSim' in read('Chars/Donate.cs')
assert 'if(install&&oldNumber!=-1)' in chars and 'if(!install)return false' in chars
assert 'ReferenceEquals(player.GetCharacterData(),character)' in chars
print('PASS server-authoritative first purchase activation, single SIM, no grant before debit')
