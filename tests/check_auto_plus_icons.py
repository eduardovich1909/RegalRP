from pathlib import Path
p=Path(__file__).resolve().parents[1]/'src_cef/src/views/player/hudevo/phonenew/components/cars/list.svelte'
s=p.read_text()
assert '<svg' in s and 'viewBox="0 0 24 24"' in s and 'aria-hidden="true"' in s, 'category controls must render SVG vectors'
assert not any(c in s for c in '▦◆◷⌂▤'), 'replace geometric glyphs'
print('PASS semantic Auto Plus icons')
