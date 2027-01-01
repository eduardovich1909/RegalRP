from pathlib import Path
root=Path('src_cef/src/views/assets/css')
assert "import './regal-scrollbars.css'" in (root/'main.js').read_text()
css=(root/'regal-scrollbars.css').read_text()
assert 'scrollbar-width: none !important' in css and 'display: none !important' in css
assert 'width: 0 !important' in css and 'height: 0 !important' in css
assert 'overflow:' not in '\n'.join(line for line in css.splitlines() if not line.lstrip().startswith(('*','/*')))
print('PASS global hidden-scrollbar policy leaves scrolling enabled')
