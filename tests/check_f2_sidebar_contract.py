from pathlib import Path
root=Path(__file__).resolve().parents[1]
folder=root/'src_cef/src/views/player/menu'
menu=(folder/'index.svelte').read_text()
bp=(folder/'elements/battlepass/index.svelte').read_text()
css=(folder/'character-menu.css').read_text()
assert 'section={battlePassTab} onSection={id=>battlePassTab=id}' in menu
assert "id:'rewards',label:'Награды'" in menu and "id:'tasks',label:'Задания'" in menu and "id:'missions',label:'Сеть заданий'" in menu
assert 'Разделы боевого пропуска' in menu and 'Разделы боевого пропуска' not in bp
assert "id:'History',label:'Детализация'" in menu
assert "page.id !== 'Fractions' || $charFractionID > 0" in menu
assert "page.id !== 'Organization' || $charOrganizationID > 0" in menu
assert "page.id !== 'Events' || $isEvent" in menu
assert 'aria-expanded=' in menu and 'aria-controls=' in menu and 'regal-nav-chevron' in menu
assert "selected=$derived(section" in bp and "onSection('rewards')" in bp
assert '.regal-character-subnav .regal-stat-tab.active{background:#f4f4f5!important' not in css
assert "'Proxima Nova','Regal Inter',Inter,Arial,sans-serif" in css
assert '#box-menu.regal-character-host{position:fixed;inset:0;width:100%;height:100%;overflow:hidden}' in css
assert '@font-face' not in css, 'sidebar must not embed private font files'
print('PASS F2 sidebar scoped navigation, actual tabs, rights, and legal font fallback')
