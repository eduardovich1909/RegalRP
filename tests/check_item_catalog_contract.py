from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
server=(root/"dotnet/resources/NeptuneEvo/Chars/Repository.cs").read_text(encoding="utf-8-sig")
flag=re.search(r'\{ ItemId\.Flag, new ItemsInfo\([^\n]+',server)
assert flag and 'Российский флаг' in flag.group(0) and 'GetHashKey("apa_prop_flag_russia_yt")' in flag.group(0), "Russian flag item must use the matching confirmed game model"
for name in ["json/itemsInfo.js","src_cef/src/json/itemsInfo.js","src_cef/src/json/clothes/itemsInfo.js"]:
    text=(root/name).read_text(encoding="utf-8-sig")
    match=re.search(r'\[ItemId\.Flag\]:\s*\{[^\n]+',text)
    assert match and "Российский флаг" in match.group(0), name+" has inconsistent flag metadata"
print("4 item catalog source contracts passed")
