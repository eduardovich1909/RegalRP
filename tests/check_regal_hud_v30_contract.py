from pathlib import Path
r=Path('src_cef/src/views/player/hudevo/elements')
left=(r/'placetime.svelte').read_text(); identity=(r/'playerinfo.svelte').read_text(); needs=(r/'survivalneeds.svelte').read_text(); quest=(r/'quest.svelte').read_text(); hints=(r/'buttonsinfo.svelte').read_text(); weather=Path('src_cef/src/store/hud.js').read_text()
assert 'worldWeatherCode' in weather and '$worldWeatherCode' in left, 'Weather enum must survive translation and select real icon'
assert '<div class="world-location">' not in left, 'Street/district/direction must not render'
assert 'data-hud-static' in identity and '$charUUID' in identity and 'ID {serverPlayerId}' not in identity, 'Show persistent character static, not transient player ID'
assert ' online' in identity, 'English online label'
assert 'data-quest-stage' in quest and 'quest.Title' in quest and '$keys[63]' in quest and '$keys[12]' not in quest, 'Quest header, actual stage and character-menu binding'
assert 'id:9' in hints and 'id:31' not in hints, 'E interaction uses actual world interaction binder, not player circle menu'
assert "rgba(231,191,85,.2)" in needs and "rgba(100,170,255,.2)" in needs, 'Individual approved 80% transparent survival tiles'
assert 'XMAS:weatherSNOW' in left, 'SNOW and XMAS use same approved icon'
assert 'VK_UP' in Path('src_client/player/bind.js').read_text().split('{//30',1)[1].split('{//31',1)[0], 'New phone default is arrow up'
print('PASS HUD v30 source contract')
