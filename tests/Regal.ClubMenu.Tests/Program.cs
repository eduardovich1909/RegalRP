using NeptuneEvo.Fractions;
static void Check(bool v,string label){if(!v)throw new Exception(label);}
foreach(int action in Enumerable.Range(-2,8))foreach(int index in Enumerable.Range(-1,5)){
 bool valid=action>=0&&action<=3&&index>=0&&index<3&&(action!=3||index==0);
 Check(ClubMenuRules.ValidRequest(action,index,12,12)==valid,$"bounds {action}/{index}");
 Check(!ClubMenuRules.ValidRequest(action,index,12,10),"different club");
}
Check(!ClubMenuRules.ValidRequest(0,0,99,99),"unknown club");
Check(!ClubMenuRules.CanManage(12,10,99,10),"different fraction");Check(!ClubMenuRules.CanManage(12,12,8,10),"ordinary member");Check(ClubMenuRules.CanManage(12,12,9,10),"deputy");Check(ClubMenuRules.CanManage(12,12,10,10),"leader");
foreach(var bad in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity,-1f,0.49f,1.51f})Check(!ClubMenuRules.TryPrice(75,bad,out _),"invalid mod");
Check(ClubMenuRules.TryPrice(75,.5f,out int price)&&price==38,".NET midpoint");Check(ClubMenuRules.TryPrice(115,.5f,out price)&&price==58,".NET midpoint");Check(ClubMenuRules.TryPrice(75,1.5f,out price)&&price==112,".NET ties-even");
Check(ClubMenuRules.QuoteMatches(75,1f,75),"exact quote");Check(!ClubMenuRules.QuoteMatches(75,1.1f,75),"price changed");Check(!ClubMenuRules.QuoteMatches(75,1f,-1),"invalid quote");
Check(ClubMenuRules.CanPerform(0,false,false),"customer buy");Check(!ClubMenuRules.CanPerform(1,false,false)&&!ClubMenuRules.CanPerform(2,false,false)&&!ClubMenuRules.CanPerform(3,false,false),"customer privilege blocked");Check(ClubMenuRules.CanPerform(1,true,false)&&ClubMenuRules.CanPerform(2,true,false)&&!ClubMenuRules.CanPerform(3,true,false),"manager only take/craft");Check(ClubMenuRules.CanPerform(3,true,true),"leader can set price");
Console.WriteLine("PASS club exact action/index/venue, management rights, authoritative prices, stale quotes and final price permission.");
