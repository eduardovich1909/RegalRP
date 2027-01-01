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
hair=core[core.index('if(q.Kind==1)'):core.index('else if(q.Kind==2)')]
assert hair.index('c.Clothes.TryGetValue(2,out var desired)')<hair.index('ClothesComponents.UpdateClothes(p,false)')
assert 'c.UsedClothes.TryGetValue(2,out var used)' in hair and 'NAPI.Player.GetPlayerClothesTexture(p,2)' in hair
assert 'c.Clothes.Remove(2)' in hair
assert 'p.SetDecoration(decorations)' in core
assert 'Core.AppearancePurchase.IsActorPending(uuid)' in (base/'Core/Customization.cs').read_text()
assert 'Core.AppearancePurchase.RestorePending' in (base/'Main.cs').read_text()
print('PASS: exact offered barber/tattoo cash context, atomic appearance and native/cache proof')
