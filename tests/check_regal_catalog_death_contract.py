from pathlib import Path
src=Path(__file__).resolve().parents[1]/'src_cef/src'
realty=src/'views/house/rieltagency'
death=src/'popups/death'
assert 'regal-realty' in (realty/'index.svelte').read_text()
assert (realty/'regal.css').is_file()
assert 'client.rieltagency.buy' in (realty/'index.svelte').read_text()
assert 'regal-unconscious' in (death/'index.svelte').read_text()
for i in [1,2,3]:
    assert f'callback: {i}' in (death/'index.svelte').read_text()
print('PASS separate realty and unconscious view contracts')
