"""Remove only the two obsolete first-online reward promotion plaques."""
from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
main=(root/'dotnet/resources/NeptuneEvo/Main.cs').read_text()
online=(root/'dotnet/resources/NeptuneEvo/Character/DailyOnlineRewardRuntime.cs').read_text()
assert 'DataName.RbBonus1' not in online and 'DataName.RbBonus2' not in online, 'obsolete 30-second reward plaques still sent'
# Keep the authoritative credit, exact factual SMS, one-time achievement and
# existing actual reward message intact. Do not suppress other HUD notices.
assert 'DailyOnlineRewardStore.Commit' in (root/'dotnet/resources/NeptuneEvo/Database/Models/Money.cs').read_text()
assert 'Players.Phone.Messages.Repository.AddSystemMessage' in online
assert 'Notify.Send(state.Player,NotifyType.Success' in online
minute=main.split('private void playedMinutesTrigger()',1)[1].split('public static void payDayTrigger(',1)[0]
assert 'OnlineReward(foreachPlayer,' not in minute
assert 'foreachCharacterData.DemorganTime <= 0' in minute
assert re.search(r'if \(foreachCharacterData\.Time\.MonthTime == 18000\)\s*\{\s*UpdateData\.RedBucks\(foreachPlayer, 500,',minute)
payday=main.split('public static void payDayTrigger(',1)[1]
assert payday.index('if (foreachCharacterData.LastHourMin < 15)')<payday.index('if (foreachAccountData.VipLvl == 3)')
for rank,rb in ((3,2),(4,5)):
    assert re.search(rf'if \(foreachAccountData\.VipLvl == {rank}\)\s*\{{\s*UpdateData\.RedBucks\(foreachPlayer, {rb},',payday)
# Original help content remains accessible rather than shown automatically.
help_text=(root/'src_cef/src/views/player/help/elements/events/Everyday.svelte').read_text()
assert 'до 400 RC за день на аккаунт' in help_text and '300 отыграннах часов' in help_text
print('PASS obsolete RB tip dispatch removed; replacement daily, monthly, VIP PayDay, SMS, actual notice and help preserved')
