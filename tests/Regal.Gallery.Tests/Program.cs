using NeptuneEvo.Players.Phone.Gallery;
static void Check(bool condition,string label){if(!condition)throw new InvalidOperationException(label);}
const string a="https://i.imgur.com/alpha.jpg",b="https://i.imgur.com/beta.png";
foreach(var value in new[]{null,"","javascript:alert(1)","http://i.imgur.com/a.jpg","https://i.imgur.com@evil.example/a.jpg","https://i.imgur.com.evil.example/a.jpg","https://i.imgur.com/a.svg","https://i.imgur.com/a.jpg?tracking=1","https://i.imgur.com/a.jpg\n"})Check(!GalleryRules.IsPhotoLink(value),$"reject {value}");
Check(GalleryRules.IsPhotoLink(a),"direct Imgur");Check(GalleryRules.IsPhotoLink(b),"png");
var owner=new List<List<object>>();var other=new List<List<object>>{new(){b,DateTime.UtcNow}};
Check(GalleryRules.TryAdd(owner,a,DateTime.UtcNow,out var row),"first add");Check(row[0].Equals(a),"exact link");Check(!GalleryRules.TryAdd(owner,a,DateTime.UtcNow,out _),"duplicate blocked");
Check(!GalleryRules.TryDelete(owner,b),"other owner's link cannot be removed");Check(other.Count==1,"other gallery intact");
owner.Add(null);owner.Add(new());owner.Add(new(){"legacy-invalid",DateTime.UtcNow});
Check(GalleryRules.TryDelete(owner,"legacy-invalid"),"legacy unsafe link remains deletable");
owner.Add(new(){a,DateTime.UtcNow});Check(GalleryRules.TryDelete(owner,a),"owned photo removed");Check(!owner.Any(x=>x!=null&&x.Count>0&&Equals(x[0],a)),"duplicate legacy link removed logically");
owner.Clear();for(int i=0;i<25;i++)Check(GalleryRules.TryAdd(owner,$"https://i.imgur.com/x{i}.png",DateTime.UtcNow,out _),"cap row");Check(!GalleryRules.TryAdd(owner,a,DateTime.UtcNow,out _),"26th rejected");
Check(!GalleryRules.TryDelete(owner,null),"null delete");Check(GalleryRules.IsRequestId(1)&&!GalleryRules.IsRequestId(0)&&!GalleryRules.IsRequestId(-1),"request ID range");
Console.WriteLine("PASS per-character photo ownership, validation, exact deletion, legacy cleanup and capacity 25.");
