from pathlib import Path
r=Path('src_cef/src/views/player/hudevo/elements')
left=(r/'placetime.svelte').read_text(); top=(r/'playerinfo.svelte').read_text()
assert 'data-hud-wallet="cash"' in left and 'data-hud-wallet="bank"' in left,'current wallet amounts belong beside native minimap'
assert '$charMoney' in left and '$charBankMoney' in left,'wallet display uses authentic stores'
assert 'targetMoney' not in top and 'targetBank' not in top,'duplicate balance in header removed'
assert 'window.serverStore.serverOnline' in top and 'window.serverStore.serverOnline' not in left
assert 'window.hudStore.street' in left and 'window.hudStore.area' in left and 'serverDateTime' in left
print('PASS HUD layout: bottom-left cash/bank, location, time and top-right server ID/online')
