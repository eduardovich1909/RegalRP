from pathlib import Path
src=Path('src_cef/src/views/vehicle/lscustom/index.svelte').read_text()
assert 'tuning-groups' in src and 'tuning-parts' in src and 'tuning-install' in src
assert 'client.custom.item' in src and 'client.custom.buy' in src and 'cef.custom.purchasePending' in src
assert 'cef.custom.model' in src and 'getVehicleArt' in src
assert '{@html' not in src
assert 'client.custom.color' in Path('src_cef/src/views/vehicle/lscustom/color.svelte').read_text()
print('LS Customs grouped current catalog, explicit preview and purchase, real name and no raw HTML.')
