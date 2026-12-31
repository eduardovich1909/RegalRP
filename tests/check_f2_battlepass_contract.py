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
print('PASS F2 Battle Pass uses one menu, read-only snapshot and no new mutation routes')
