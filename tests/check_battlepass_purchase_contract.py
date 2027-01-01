from pathlib import Path
src=(Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo/BattlePass/Repository.cs').read_text(encoding='utf-8-sig')
premium=src.split('public static void BuyPremium(',1)[1].split('private static int MaxExp',1)[0]
levels=src.split('public void BuyLvl(',1)[1].split('//Миссии',1)[0]
assert 'BattlePassPurchase.TryUnlockPremium' in premium, 'premium grant precedes / ignores the actual RB debit'
assert 'battlePassData.IsPremium = true' not in premium, 'direct award bypass'
assert 'BattlePassPurchase.TryGetOffer' in levels, 'untrusted level offer index must be bounded'
assert 'BattlePassPurchase.TryBuyLevels' in levels, 'level grant must depend on accepted debit'
assert 'AddLvl(player, buyLvl.Lvl)' not in levels, 'old grant-first path is still reachable'
assert 'BalanceWritesOpen' in levels and 'DonatePack.IsDonate(player)' in levels, 'level purchase must use active balance session and respect pending payment'
print('PASS old Battle Pass premium and level remotes validate and debit before grant')
