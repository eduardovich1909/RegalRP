"""Entry-point and CEF contract for the starter chain's dialogue actions."""
from pathlib import Path
import json
root = Path(__file__).resolve().parents[1]
base = root/'dotnet/resources/NeptuneEvo/Quests'
q = (base/'qMain.cs').read_text(encoding='utf-8-sig')
z = (base/'Main/Zdobich.cs').read_text(encoding='utf-8-sig')
perform = q[q.index('public static void QuestPerform'):q.index('[RemoteEvent("server.quest.take")]')]
take = q[q.index('public static void QuestTake'):q.index('[RemoteEvent("server.quest.action")]')]
for scope,action in [(perform,'Perform'),(take,'Take')]:
    check = f'StarterQuestAction.{action}'
    assert check in scope, f'{action}: no server-side starter action authorization'
    assert scope.index(check) < scope.index('TryFinishQuestConversation(player, questData)'), f'{action}: must authorize before clearing or rewarding'
    assert scope.index(check) < scope.index('Zdobich.'+action+'(')
assert 'characterData.Handshaked++;' not in z, 'Accepting dialogue is not a handshake with another player'
assert 'questData.Status = 0;' in z and 'questData.Complete = false;' in z, 'Continued dialogue must track the new stage state'
data = json.loads((root/'src_cef/src/json/quests/npc_zdobich.json').read_text())
reward_lines = {int(k) for k,v in data.items() if any(b.get('type')=='perform' for b in v.get('buttonsSuccess',[]))}
assert reward_lines == {2,7,8,9,10,11,20,21,23,24,25,26,28,29,30,31,33}
assert data['6']['buttons'][0]['type']=='perform' and data['34']['buttons'][0]['type']=='perform'
print('Starter quest RPC and real CEF dialogue contracts passed.')
# The old timer used a background worker, then read whatever character currently
# occupied player and mutated quests after UpdateTake had reset completion.
assert 'Zdobich.Take(player, questData);' in take, 'starter acceptance must use exact consumed dialogue, not just line'
starter_take = z[z.index('public static void Take('):z.index('private static void OpenSuccess')]
assert 'QuestSelection.TryAcceptStarter(' in starter_take, 'acceptance must preserve authoritative completed row'
assert 'QueueAcceptedOpen(' in starter_take, 'only guarded presentation can be deferred'
queue_open = starter_take[starter_take.index('private static void QueueAcceptedOpen'):]
assert 'isnapitask: true' in queue_open, 'native callback must run on main thread'
assert 'MatchesStarterSnapshot(' in queue_open and 'ConversationScope.IsCurrent(' in queue_open and 'player.GetQuest() != null' in queue_open, 'stale callback must not retarget actor, row, or dialogue'
assert 'UpdateQuestsComplete(' not in queue_open and 'UpdateQuestsStage(' not in queue_open and 'UpdateQuestsLine(' not in queue_open, 'delayed callback cannot apply acceptance progress'
print('Starter acceptance and delayed presentation contract passed.')
