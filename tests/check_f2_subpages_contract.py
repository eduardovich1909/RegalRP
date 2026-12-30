from pathlib import Path
root=Path(__file__).resolve().parents[1]/'src_cef/src/views/player/menu/elements'
for name,classes in {'quests':['regal-quest-layout','regal-quest-progress','regal-quest-action'], 'rewardslist':['regal-reward-grid','regal-reward-state'], 'settings':['regal-settings-layout','regal-settings-tabs']}.items():
    p=root/name
    text='\n'.join(f.read_text() for f in p.rglob('*.svelte'))
    for c in classes: assert c in text, f'{name}: missing {c}'
    assert (p/'regal.css').is_file(), f'{name}: separate stylesheet missing'
print('PASS separate F2 subpage redesign contracts')
