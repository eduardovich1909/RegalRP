"""Static server retirement guard. Not a game or database integration test."""
from pathlib import Path
import re
r = Path(__file__).resolve().parents[1]
src = (r / 'dotnet/resources/NeptuneEvo/MoneySystem/Donations.cs').read_text()
gift, donate = src.split('[RemoteEvent("giftdonate")]', 1)[1].split('[RemoteEvent("donate")]', 1)
assert 'NotifyType.Error' in gift
assert 'Премиальная валюта привязана к аккаунту. Передача другим игрокам недоступна.' in gift
assert 'временно' not in gift
for unsafe in ('UpdateData.RedBucks', 'MySQL.', 'MySqlCommand', 'CommandText', 'GetPlayerToLogin', 'NotifyType.Success', 'AddDonateUpdate', 'GameLog.AccountLog', '.RedBucks', 'NextGiftDonate', 'Trigger.ClientEvent'):
    assert unsafe not in gift, unsafe
# The rejection-only endpoint may read session/account identity and send an
# error. Only error diagnostics are permitted if the rejection itself throws.
calls = re.findall(r'([A-Za-z_][\w.]*)\(', gift)
assert set(calls) <= {'GiftDonate','if','player.GetSessionData','player.GetAccountData','Notify.Send','catch','Log.Write','e.ToString'}, calls
assert re.search(r'if\s*\(id == 999\)\s*\{\s*GiftDonate\(player, data, 0\);\s*return;\s*\}', donate), 'stale legacy donate(999) must return before persistence'
assert donate.index('if (id == 999)') < donate.index('var accountData') < donate.index('UpdateData.RedBucks')
client = (r / 'src_client/player/donatemenu.js').read_text()
assert 'callRemote("giftdonate"' not in client
assert 'global.binderFunctions.o_donate = () => {};' in client
# No current CEF calls were present on the inspected branch.
for p in (r / 'src_cef/src').rglob('*'):
    if p.suffix in {'.svelte', '.js', '.ts', '.mjs'}:
        text = p.read_text(encoding='utf-8-sig')
        assert not re.search(r'\b(?:giftdonate|donbuy)\b', text), p
print('PASS: retired server RB gift endpoint and legacy donate(999) reject before any balance/log/DB mutation; no current CEF gift binding (static guard).')
