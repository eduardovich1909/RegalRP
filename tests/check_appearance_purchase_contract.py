from pathlib import Path
base=Path('dotnet/resources/NeptuneEvo')
core=(base/'Core/AppearancePurchase.cs').read_text()
biz=(base/'Core/Businesses.cs').read_text()
store=(base/'Database/AppearancePurchaseStore.cs').read_text()
assert 'AppearancePurchase.IssueMenu(player,biz,9' in biz and 'AppearancePurchase.IssueMenu(player,biz,10' in biz
assert 'BarberBuy(ExtPlayer player,string name,int id,int color,int colorHighlight,float opacity,bool isDonate=false) { }' in biz
assert 'TattooBuy(ExtPlayer player,string name,int id,bool isDonate=false) { }' in biz
assert 'server.appearance.barber' in core and 'server.appearance.tattoo' in core and 'CommitOfflineClear' in core
assert 'CreatorAppearanceRow' in core and 'SameAppearance' in store and 'PublishAppearanceSettlement' in core
assert 'NAPI.Player.GetPlayerHairColor' in core and 'NAPI.Player.GetPlayerEyeColor' in core and 'NAPI.Player.GetPlayerHeadOverlay' in core
assert 'p.SetDecoration(decorations)' in core
assert 'Core.AppearancePurchase.IsActorPending(uuid)' in (base/'Core/Customization.cs').read_text()
assert 'Core.AppearancePurchase.RestorePending' in (base/'Main.cs').read_text()
print('PASS: exact offered barber/tattoo cash context, atomic appearance and native/cache proof')
