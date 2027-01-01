from pathlib import Path
src=Path('src_cef/src/views/business/clothes/index.svelte').read_text()
assert 'RegalClothing' in src and 'RegalBarber' in src and 'RegalTattoo' in src
assert 'client.shop.purchaseReady' in src and 'cef.shop.purchaseReady' in src
assert 'selectOpacity = 1;' in src and 'Math.min(1' in src
assert 'dictionary!==selectMenu.dictionary' in src
for filename in ['RegalClothing.svelte','RegalBarber.svelte','RegalTattoo.svelte']:
    part=Path('src_cef/src/views/business/clothes')/filename
    view=part.read_text()
    assert '{@html' not in view and 'purchaseReady' in view 
print('Fitting interfaces separated, real price/offer, label safety and normalized overlay opacity.')
shell=Path('src_cef/src/views/business/clothes/RegalFittingShell.svelte').read_text()
assert 'charMoney' in shell and 'accountRedbucks' in shell and '{@html' not in shell
