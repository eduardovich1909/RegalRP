from pathlib import Path
root=Path(__file__).resolve().parents[1]
menu=(root/'src_cef/src/views/player/menu/index.svelte').read_text()
server=(root/'dotnet/resources/NeptuneEvo/BattlePass/Repository.cs').read_text(encoding='utf-8-sig')
assert "id:'BattlePass'" in menu, 'F2 does not expose a battle pass page'
assert 'server.battlepass.f2.load' in server, 'No scoped battle pass snapshot remote'
client=(root/'src_client/battlepass/f2.js').read_text()
assert 'CharacterMenuActive' in client and 'rpc.battlepass.f2.snapshot' in client
assert 'setView(' not in client and 'menuOpen(' not in client
component=(root/'src_cef/src/views/player/menu/elements/battlepass/index.svelte').read_text()
assert 'setGroup' not in component and 'battlepass.take' not in component and 'battlepass.buy' not in component
assert 'server.battlepass.f2.claim' in server
claim=server.split('[RemoteEvent("server.battlepass.f2.claim")]',1)[1].split('[RemoteEvent',1)[0]
assert 'ClaimOne(player,index,premium,true)' in claim and 'BattlePassF2ClaimScope.Consume(token,actor,season' in claim
assert 'ReferenceEquals(Main.GetPlayerByUUID(actor),player)' in claim and 'season!=(int)SeasonId' in claim
assert 'client.battlepass.f2.claim' in component and 'server.battlepass.f2.claim' in client
assert 'server.battlepass.take' not in client and 'server.battlepass.buy' not in client

assert 'PrewarmF2(ExtPlayer player, int request, int actor)' in server and '=> ReadF2(player, request, actor, false);' in server
read=server.split('private static void ReadF2',1)[1].split('[RemoteEvent',1)[0]
assert 'if (authorizeClaim) session.BattlePassF2ClaimScope.Clear();' in read
assert 'if (authorizeClaim)\n                        Trigger.ClientEvent(player, "client.battlepass.f2.result"' in read
assert 'Trigger.ClientEvent(player, "client.battlepass.f2.prewarm.result", request, actor, raw);' in read
assert 'Загрузка боевого пропуска' not in component and 'value?.claimable===true' in component
print('PASS F2 Battle Pass uses one menu and scoped durable claims only')
