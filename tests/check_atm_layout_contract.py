"""CEF ATM redesign preserves the remote protocol and requires explicit user actions."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
base=root/'src_cef/src/views/player/atm'
main=(base/'index.svelte').read_text();menu=(base/'elements/menu.svelte').read_text();inp=(base/'elements/input.svelte').read_text();biz=(base/'elements/business.svelte').read_text();css=(base/'css/main.css').read_text()
assert 'regal-atm-panel' in main and 'FLEECA' in main and 'charBankMoney' in main, 'new ATM layout must retain dynamic bank balance'
assert 'executeClient("atmCB", type, index)' in main and 'window.atm' in main, 'legacy ATM route maintained'
assert 'on:click={() => onSelectMain(index)}' in menu and 'onSelectMain(-1)' in menu, 'five menu operations and exit use original indices'
assert 'executeClient("atmVal", value)' in inp and 'executeClient("atmCB", type, 0)' in inp, 'amount input/back maintain protocol'
assert 'on:click={() => selectBusiness(index)}' in biz and '{emulPress(index)}' not in biz, 'business list must never auto-select on render'
assert 'atmOpen' in (root/'src_client/player/atm.js').read_text(), 'original client bridge remains'
assert '#21894c' in css.lower() and 'Inter' in css, 'Fleeca green and Inter from approved design'
print('PASS ATM route, explicit action indices, validated input, and Fleeca layout')
