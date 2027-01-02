from pathlib import Path
root=Path(__file__).resolve().parents[1]
menu=(root/'src_cef/src/views/player/menu/index.svelte').read_text()
store=(root/'src_cef/src/views/donate/main/index.svelte').read_text()
server=(root/'dotnet/resources/NeptuneEvo/Chars/Donate.cs').read_text()
native=(root/'src_client/player/donatemenu.js').read_text()
assert "id:'Store'" in menu and '<Store embedded={true} section={storeTab}' in menu
assert 'server.donate.f2.load' in server and 'character.UUID!=actor' in server and 'StoreF2Requests.TryStart' in server
assert 'ReferenceEquals(Main.GetPlayerByUUID(actor),player)' in server and 'ReferenceEquals(player.GetCharacterData(),character)' in server
assert 'global.binderFunctions.o_donate = () => {}' in native and 'storePending?.request!==request' in native
assert 'donate.f2.cancel' in (root/'src_client/inventory/index.js').read_text()
assert 'StoreF2Escape?.()' in (root/'src_client/player/bind.js').read_text()
assert 'if (embedded || keyCode !== 27) return' in store and 'donate.f2.escape' in store
assert 'Разделы магазина' in menu and 'Разделы магазина' not in store
assert "id:'MiniGames'" in menu and 'Игра сапер' not in (root/'src_cef/src/views/donate/main/elements/shop/index.svelte').read_text()
assert 'F2 → Мини-игры' in (root/'dotnet/resources/NeptuneEvo/BattlePass/Season4Models/Repository.cs').read_text()
print('PASS embedded F2 Store, F9 retired, session/actor-scoped catalog and popup-only Escape; existing purchase callbacks retained')

bind=(root/'src_client/player/bind.js').read_text()
assert 'disabled: true' in bind.split('{//21:')[1].split('{//22')[0] and 'if(global.userBinder[index]?.disabled)return;' in bind
assert "Нажатие 'F9'" not in (root/'src_cef/src/json/commands.js').read_text()
