"""Keep the old project wordmark out of the three active case descriptions."""
from pathlib import Path
import json
import re

root = Path(__file__).resolve().parents[1]
source = (root / "dotnet/resources/NeptuneEvo/Chars/Repository.cs").read_text(encoding="utf-8-sig")
config = json.loads((root / "settings/rouletteCasesData.json").read_text(encoding="utf-8-sig"))
expected = "Все или ничего! Хочешь рискнуть и стать обладателем легендарной кофты? Тогда крути кейс!"
case = next(row for row in config if row["ItemId"] == 261)
assert case["Desc"] == expected, "Configured case description still shows the previous project branding"
assert case["Name"] == "Легендарный кейс" and case["Price"] == 5555 and case["Image"] == "keys_11"
row = re.search(r'new RouletteCaseData\(ItemId\.Case11,[^\n]+', source)
assert row and expected in row.group(0) and ', 5555,' in row.group(0) and '"keys_11"' in row.group(0)
item = re.search(r'\{ ItemId\.Case11, new ItemsInfo\([^\n]+', source)
assert item and expected in item.group(0) and '"inv-item-case11"' in item.group(0)
assert 'Settings.ReadAsync("rouletteCasesData", RouletteCasesData)' in source
assert 'NeptuneEvo / RedAge RP 3.0' in (root / 'THIRD_PARTY_NOTICES.md').read_text(encoding='utf-8-sig')
asset = root / 'client_packages/game_resources/raw/redage_textures_001.ytd'
assert asset.is_file(), "The legacy native dictionary remains required by current client calls"
assert asset.read_bytes().startswith(b'RSC7'), "Native dictionary must remain an actual RSC7 resource"
print('PASS: configured/default/inventory case descriptions, price and technical compatibility; attribution preserved')

# Live award messages, not currency keys, balance mutations, or audit history.
daily = (root / "dotnet/resources/NeptuneEvo/Character/DailyOnlineRewardRuntime.cs").read_text(encoding="utf-8-sig")
assert 'string msg=$"Награда за активный онлайн: начислено {credit} RC.";' in daily
assert 'Trigger.ClientEvent(state.Player,"client.accountStore.Redbucks",balance);' in daily
assert 'Models.DefaultNumber.RegalRP,msg,DateTime.Now)' in daily and 'NotifyPosition.BottomCenter,msg,5000)' in daily
happy = (root / "dotnet/resources/NeptuneEvo/World/PayDayBonus/Repository.cs").read_text(encoding="utf-8-sig")
assert '{Main.DonateSettings.HappyHoursRB} RC уже зачислены на твой аккаунт.' in happy
assert 'UpdateData.RedBucks(foreachPlayer, Main.DonateSettings.HappyHoursRB,' in happy
assert 'Розыгрыш {Main.DonateSettings.HappyHoursRB} Regal Coins' in happy
festive = (root / "dotnet/resources/NeptuneEvo/Events/Festive.cs").read_text(encoding="utf-8-sig")
assert '$"Обмен {EventCoinsName} | 3 = 1 RC"' in festive
assert '"Вводите числа, кратные 3 - 3, 6, 9 и т.д.", 3, "sell_festive"' in festive
main = (root / "dotnet/resources/NeptuneEvo/Main.cs").read_text(encoding="utf-8-sig")
assert 'DataName.SucTradeCoins, limit, prefix, rb' in main
ru = (root / "dotnet/resources/Localization/Lang/LibraryRu.cs").read_text(encoding="utf-8-sig")
assert 'RuText[DataName.SucTradeCoins] = "Вы успешно обменяли {0} коин{1} на {2} RC";' in ru
print('PASS: player-facing daily reward, happy-hours award, festive exchange title and existing success translation use RC')
