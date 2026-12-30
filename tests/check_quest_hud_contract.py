"""Both quest screens must render the same authoritative snapshot."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
store=(root/'src_cef/src/store/quest.js').read_text()
hud=(root/'src_cef/src/views/player/hudevo/elements/quest.svelte').read_text()
f2=(root/'src_cef/src/views/player/menu/elements/quests/index.svelte').read_text()
server=(root/'dotnet/resources/NeptuneEvo/Quests/qMain.cs').read_text(encoding='utf-8-sig')
assert 'client.quest.selectQuest.Clear' in store, 'no single authoritative marker rebuild, empty HUD snapshot leaves previous objective'
assert 'client.quest.selectQuest.Add' in store
assert 'client.quest.selectQuest.Clear' not in hud and 'client.quest.selectQuest.Clear' not in f2
assert 'storeQuests.subscribe' not in hud and 'selectQuest.subscribe' not in hud
assert 'q.Complete' in server and 'q.Status' in server
complete=server[server.index('public static void UpdateQuestsComplete'):server.index('public static void UpdateQuestsLine')]
assert 'InitQuests(player, characterData.QuestsData)' in complete, 'completion did not publish new snapshot'
assert 'quests[0].Status == 1 && quests[0].Complete' in server
print('Quest HUD/F2, native marker ownership and server completion contracts passed.')
