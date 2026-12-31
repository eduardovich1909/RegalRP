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
# All real Stage11 payout paths must credit only their accepted payment, after
# the existing payout mechanism, and never rely on a resettable session counter.
jobs = {'Bus':2,'Collector':1,'Electrician':1,'Gopostal':1,'Lawnmower':2,'Lumberjack':1,'Miner':1,'Truckers':1}
import re
for job,count in jobs.items():
    source=(root/f'dotnet/resources/NeptuneEvo/Jobs/{job}.cs').read_text(encoding='utf-8-sig')
    calls=re.findall(r'if \((quest(?:Bonus)?Paid)\)\s+qMain.RecordStarterEarnings\(player, characterData, sessionData, (payment|bonusPay|totalmoney)\);',source)
    assert len(calls)==count and 'WorkData.PointsCount' not in source, f'{job}: credit must use persisted progress following successful payment'
    for flag, amount in calls:
        assert re.search(rf'(?:var|bool) {flag} = (?:MoneySystem\.)?Wallet.Change\(player, {amount}\);',source), f'{job}: missing exact payout result'
taxi=(root/'dotnet/resources/NeptuneEvo/Players/Phone/Taxi/Orders/Repository.cs').read_text(encoding='utf-8-sig')
mechanic=(root/'dotnet/resources/NeptuneEvo/Core/MechanicService.cs').read_text(encoding='utf-8-sig')
assert 'WorkData.PointsCount' not in taxi and 'WorkData.PointsCount' not in mechanic
assert taxi.index('if(!committed)') < taxi.index('qMain.RecordStarterEarnings(player, characterData, sessionData, price);')
assert 'Quests.qMain.RecordStarterEarnings(seller, sc, ss, receipt.Price, notifyProgress: false);' in mechanic
print('Starter earnings payout entry points passed.')
