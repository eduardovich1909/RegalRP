"""Native clothes ACK ordering, authoritative data and failure recovery contract."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
c=(root/'dotnet/resources/NeptuneEvo/Chars/ClothesComponents.cs').read_text(encoding='utf-8-sig')
p=c[c.index('public static void UpdateClothes('):c.index('public static void ClearClothes(ExtPlayer player, bool gender)')]
# A native exception or rejected high DLC drawable must never mark the desired
# value applied, nor erase its pending retry. Read back native drawable+texture.
assert p.index('NAPI.Player.SetPlayerClothes(player, useClothes)') < p.index('characterData.UsedClothes[clothes.Key] = clothes.Value;')
assert 'NAPI.Player.GetPlayerClothesDrawable(player, clothes.Key)' in p
assert 'NAPI.Player.GetPlayerClothesTexture(player, clothes.Key)' in p
assert 'characterData.Clothes.Remove(clothes.Key)' in p and 'characterData.Clothes.Clear()' not in p
assert p.index('NAPI.Player.SetPlayerClothes(player, useClothes)') < p.index('qMain.UpdateQuestsStage')
a=c[c.index('public static void SetAccessories(ExtPlayer player'):c.index('public static void SetClothes(ExtPlayer player')]
assert a.index('NAPI.Player.SetPlayerAccessory(player, slot, drawable, texture);') < a.index('characterData.Accessory[slot] = new ComponentVariation(drawable, texture);')
assert 'NAPI.Player.GetPlayerAccessoryDrawable(player, slot)' in a
assert 'NAPI.Player.GetPlayerAccessoryTexture(player, slot)' in a
print('PASS native clothing ACK ordering, exact variant readback, pending retry and prop cache')
