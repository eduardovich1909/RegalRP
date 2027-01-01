"""The approved passport uses live fields and the existing legal license mapping."""
from pathlib import Path
p=Path('src_cef/src/views/player/documets/passport/index.svelte').read_text()
shell=Path('src_cef/src/views/player/documets/index.svelte').read_text()
assert 'class="regal-passport"' in p, 'approved graphite passport not wired into real component'
assert 'font-family:' in p and 'Regal Inter' in p
for v in ('gender','name','surname','dateReg','cardNO','lic'): assert f'export let {v}' in p
for icon in ('moto','car','truck','boat','helipad','drone','gun','medical','health'): assert f'inv-lic-{icon}' in p
assert 'data-passport-license' in p and 'data-active' in p and 'lic?.[index]' in p
assert 'Male' in p and 'Female' in p and 'pad(cardNO)' in p
assert 'regal-passport-shell' in shell and 'handleKeyUp(event)' in shell
assert '10000' in shell and "executeClient ('dochide')" in shell
print('PASS approved passport source contract: active route, exact identity props, real licenses and ESC')
