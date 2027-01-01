from pathlib import Path
root=Path(__file__).resolve().parents[1]
src=(root/'dotnet/resources/NeptuneEvo/BattlePass/Repository.cs').read_text(encoding='utf-8-sig')
save=src.split('public static async Task Save(',1)[1].split('[Command',1)[0]
assert '.Set(bt => bt.TookReward' not in save, 'ordinary save can overwrite a committed receipt with stale state'
claim=src.split('[RemoteEvent("server.battlepass.take")]',1)[1].split('public static void BuyPremium',1)[0]
assert 'ClaimBattlePassReward' in claim or 'ClaimOne(' in claim, 'real claim must call the durable settlement path'
assert 'GiveBonus(player,' not in claim and '.TookReward.Add(' not in claim and '.TookRewardPremium.Add(' not in claim, 'claim-first legacy grant path still reachable'
money=(root/'dotnet/resources/NeptuneEvo/Database/Models/Money.cs').read_text(encoding='utf-8-sig')
assert 'BattlePassClaimStore.Claim(' in money, 'missing balance/warehouse gate settlement'
print('PASS Battle Pass real claim routes use durable settlement, and stale periodic save cannot erase receipts')
