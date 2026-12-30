"""Quest conversation credit must consume an actual server-issued selection."""
from pathlib import Path
root = Path(__file__).resolve().parents[1]
src = root/'dotnet/resources/NeptuneEvo'
q=(src/'Quests/qMain.cs').read_text(encoding='utf-8-sig')
p=(src/'Handles/ExtPlayer.cs').read_text(encoding='utf-8-sig')
clear=q[q.index('public static void QuestClear'):q.index('public static bool SetQuests')]
assert 'var questData = player.GetQuest();' in clear, 'raw no-dialog QuestClear currently earns pass task 97'
assert 'TryFinishQuestConversation(player, questData)' in clear
perform=q[q.index('public static void QuestPerform'):q.index('[RemoteEvent("server.quest.take")]')]
take=q[q.index('public static void QuestTake'):q.index('[RemoteEvent("server.quest.action")]')]
assert 'if (!TryFinishQuestConversation(player, questData)) return;' in perform
assert 'if (!TryFinishQuestConversation(player, questData)) return;' in take
assert q.count('BattlePass.Repository.UpdateReward(player, 97)')==1
finish=q[q.index('private static bool TryFinishQuestConversation'):q.index('[RemoteEvent("server.quest.perform")]')]
assert finish.index('player.TryConsumeQuest(shown)') < finish.index('UpdateReward(player, 97)')
assert finish.index('shown.ConversationScope.IsCurrent(') < finish.index('UpdateReward(player, 97)')
assert 'Main.GetPlayerByUUID(c.UUID)' in finish and 'session?.IsConnect' in finish
assert 'quest.BindConversation(AccountData, CharacterData, SessionData)' in p
assert 'QuestConversationScope.TryConsume(ref Quest, expected)' in p
print('Quest conversation: no-dialog, exact consume-before-credit and session binding contracts passed.')
