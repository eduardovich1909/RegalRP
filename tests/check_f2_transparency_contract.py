"""The game is visible through the F2 backdrop, not through readable data cards."""
from pathlib import Path
css=Path('src_cef/src/views/player/menu/character-menu.css').read_text()
assert '#box-menu.regal-character-host{background:rgba(11,13,18,.64);color:#f5f5f7}' in css, 'F2 still has an opaque fullscreen backdrop'
assert '#box-menu .regal-character-shell{background:#000000' in css and '#box-menu .regal-character-sidebar,#box-menu .regal-character-main{background:transparent;border-color:transparent' in css, 'F2 still has separate underlay panels'
assert '--graphite-card:#111113' in css and '.regal-stat-metric{' in css
assert '.regal-character-subnav .regal-stat-tab.active{background:#131315;color:#f5f5f6' in css
assert 'background: rgba(11,13,18,.64);' in Path('src_cef/src/views/house/rieltagency/regal.css').read_text()
print('PASS F2 world backdrop translucent; single black underlay and graphite cards remain solid')
