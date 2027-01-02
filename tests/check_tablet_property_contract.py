"""Source integration guards; actual .NET and GTA require separate CI/live run."""
from pathlib import Path
r=Path('.')
server=r/'dotnet/resources/NeptuneEvo'
read=lambda p:(server/p).read_text(encoding='utf-8-sig')
events=read('Players/Phone/Property/Businesses/Events.cs')
repo=read('Players/Phone/Property/Businesses/Repository.cs')
assert 's.SelectData.TabletPropertyRequest==request&&s.SelectData.SelectedBiz==bizId&&c.BizIDs.Contains(bizId)' in events
assert 'biz.Owner==player.Name' in events and 'ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)' in events
for action in ('extraCharge','addOrder','cancelOrder','maxProducts','sell','loadStats','close'):
    assert f'[RemoteEvent("server.tablet.business.{action}")]' in events
for response in ('init','cAddOrder','successCancel','cExtraCharge'):
    start=repo.index(f'"client.phone.business.{response}"')
    assert 'sessionData.SelectData.TabletPropertyRequest' in repo[start:repo.index(';',start)]
assert repo.count('if(sessionData.SelectData.TabletPropertyRequest>0)GetData(player,bizId);')>=3
assert 'd.TabletBulkOrderToken=Guid.Empty;' in repo and 'd.TabletBulkOrderSnapshot!=BulkSnapshot(biz)' in repo
assert 'MaxProductsConfirm(player,true)' in repo and 'TabletPropertyRequest>0&&!tabletConfirmed' in repo
assert 'ConfirmTabletBulk(player,bulkToken,yes' in read('Main.cs')
h=read('Players/Phone/Property/Houses/Repository.cs');assert 'session.SelectData.TabletHouseRequest!=request' in h and 'TabletHouseOwnsLock' in h
assert 'house.ID!=houseId' in h and 'houseData.Add("scope",characterData.UUID)' in h and 'HouseResident.Issue(player),request)' in h
history=read('Businesses/History/Repository.cs');assert 'session.SelectData.TabletPropertyRequest!=request' in history and 'bizId,actor,request)' in history
gps=read('Players/Phone/Gps/Repository.cs');assert 'OnTabletPropertyWaypoint' in gps and 'character.BizIDs.Contains(id)&&BusinessManager.BizList.TryGetValue(id' in gps and 'house.ID==id' in gps
phone=r/'src_cef/src/views/player/hudevo/phonenew';assert "link:'property'" not in (phone/'components/mainmenu.svelte').read_text() and "import property from" not in (phone/'index.svelte').read_text()
assert 'mp.events.call(clientName + "property.open")' not in (r/'src_client/phone/index.js').read_text()
family=read('Organizations/Tablet/Overview.cs')
assert '[RemoteEvent("server.tablet.family.load")]' in family and 'FamilyTabletReadRequests.TryStart' in family
assert 'ReferenceEquals(player.GetSessionData(),session)' in family and 'ReferenceEquals(player.GetAccountData(),account)' in family
assert 'ReferenceEquals(player.GetCharacterData(),character)' in family and 'ReferenceEquals(Main.GetPlayerByUUID(actor),player)' in family
assert 'Monitor.TryEnter(Manager.MembershipGate)' in family and 'ReferenceEquals(Manager.GetOrganizationMemberData(actor,member.Id),member)' in family
assert 'Manager.AllMembers.TryGetValue(member.Id,out var members)' in family and 'ReferenceEquals(Manager.GetOrganizationData(member.Id),org)' in family
assert 'tabletSession,request,actor,id,body' in family
assert 'Wallet.Change' not in family and '.Update(' not in family and '.Insert(' not in family
tablet=r/'src_cef/src/views/player/tablet'
view=(tablet/'index.svelte').read_text();style=(tablet/'tablet.sass').read_text();roster=(tablet/'family.svelte').read_text()
assert 'class:rt-home-shell={page===' in view and "{#if page!=='home'}" in view
assert 'aria-label={item.label}' in view and 'rt-home-summary' in view
assert 'background: #080809' in style and 'background: #131315' in style and 'color: #8f8f95' in style
assert "client.tablet.property.inputFocus" in roster and 'Поиск участника' in roster and 'Участники не найдены.' in roster
print('PASS server actor/request scope, exact bulk token, GPS identity, phone entry and prefetch removed; tablet launcher, F2 palette, roster filtering and focus')
