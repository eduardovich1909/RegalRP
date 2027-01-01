from pathlib import Path
src=Path(__file__).resolve().parents[1]/'src_cef/src'
realty=src/'views/house/rieltagency'
death=src/'popups/death'
assert 'regal-realty' in (realty/'index.svelte').read_text()
assert (realty/'regal.css').is_file()
assert 'client.rieltagency.buy' in (realty/'index.svelte').read_text()
index=(realty/'index.svelte').read_text()
css=(realty/'regal.css').read_text()
houses=(realty/'elements/rielt-house.svelte').read_text()
details=(realty/'elements/hrielt-info.svelte').read_text()
business=(realty/'elements/brielt-info.svelte').read_text()
assert 'regal-realty-breadcrumb' in index and 'aria-pressed' in index
assert 'onSortTypeChange' in index and 'export let sortType' in houses
assert 'repeat(4,minmax(0,1fr))' in css and 'rgba(11,13,18,.64)' in css and '#1c1c1e' in css
assert '#efeff1' in css and '#D6293E' not in css and '#d66b80' not in css
assert 'regal-realty-hero' in details and 'Гаражных мест' in details
assert '(selectData[1]+1)*buyPrice' in details and 'buyPrice' in business
assert 'а не покупка дома' in details and 'а не покупка бизнеса' in business
assert 'client.rieltagency.close' in index

assert 'regal-unconscious' in (death/'index.svelte').read_text()
for i in [1,2,3]:
    assert f'callback: {i}' in (death/'index.svelte').read_text()
print('PASS separate realty and unconscious view contracts')
