"""Owner-approved cleanup of eight decorative map entries, not gameplay systems."""
from pathlib import Path
root=Path('dotnet/resources/NeptuneEvo')
main=(root/'Main.cs').read_text();fabrication=(root/'Fractions/Fabrication.cs').read_text();gps=(root/'Players/Phone/Gps/Repository.cs').read_text()
for snippet in ('DataName.Theather), new Vector3(683.739, 570.40, 130.46)', 'DataName.Yacht), new Vector3(-2070.151, -1023.134, 11.9)', '"Пляжные вечеринки", new Vector3(-1497.7688, -1484.525, 5.7608714)', '"Пляжные вечеринки", new Vector3(-1705.88, -970.7998, 8.648665)', '"Остров", new Vector3(5024.207, -5122.8962, 3.701595)'):
    assert snippet not in main, f'decorative blip still created: {snippet}'
for title in ('Кафе Stand Up','Китайский ресторан','White Company'):
    assert f'"{title}"' not in fabrication, f'decorative blip remains: {title}'
for title in ('Полуостров','Танцпол','Остров','Кафе Stand Up','Китайский ресторан','Амфитеатр'):
    assert f'new GpsItem("{title}"' not in gps, f'F3 still offers removed location: {title}'
for title in ('Клуб Bahama Mamas West','Клуб Vanilla','Клуб Tequilla'):
    assert f'Main.BlipData(121, "{title}"' in fabrication and f'new GpsItem("{title}"' in gps
for title in ('Склад','Мебельный магазин','Продавец питомцев','Суд','Главный рынок'):
    assert f'new GpsItem("{title}"' in gps, f'active location missing: {title}'
for title in ('Черный рынок','Чёрный рынок'):
    assert f'new GpsItem("{title}"' not in gps, 'retired black market must not appear in F3'
print('PASS eight decorative blips, retired black market GPS and six matching F3 entries removed; active locations preserved')
# The owner approved all illustrated replacement options except car showrooms.
biz=(root/'Core/Businesses.cs').read_text();import re
blips=biz.split('public static int[] BlipByType = new int[16]',1)[1].split('};',1)[0]
assert [int(i) for i in re.findall(r'^\s*(\d+),',blips,re.M)]==[52,361,530,523,225,226,110,73,628,75,71,362,72,100,273,669]
for path,anchor in (
 ('Core/PublicParking.cs','CreateBlip(357,Position(site.Booth),.6f,38,"Автосервис парковки"'),
 ('Fractions/Manager.cs','Main.BlipData(184, "News"'),
 ('Fractions/Manager.cs','Main.BlipData(61, LangFunc.GetText(LangType.Ru, DataName.Bolnica)'),
 ('Chars/Stock.cs','Main.BlipData(501, "Хранилище \'GoPostal\'"'),
 ('Jobs/Truckers.cs','Main.BlipData(477, LangFunc.GetText(LangType.Ru, DataName.ZagruzkaTovara)'),
 ('Houses/Rieltagency/Repository.cs','Main.BlipData(350, LangFunc.GetText(LangType.Ru, DataName.Rieltorskoye)')):
    assert anchor in (root/path).read_text(),path
print('PASS 11 approved replacement categories, all automobile showroom sprite IDs unchanged')
