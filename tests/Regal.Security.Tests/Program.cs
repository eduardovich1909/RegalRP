using NeptuneEvo.Chars;
using NeptuneEvo.Accounts;
using NeptuneEvo.Functions;
using NeptuneEvo.MoneySystem;
using System.Security.Cryptography;
using System.Text;
int passed=0;
void Check(bool value,string label){if(!value)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);passed++;}
var p="Regal-кирилл-2026";
var h1=PasswordHash.Hash(p);var h2=PasswordHash.Hash(p);
Check(h1!=h2,"salt uniqueness");
Check(PasswordHash.Verify(p,h1,out var legacy)&&!legacy,"correct Unicode password");
Check(!PasswordHash.Verify("Regal-кирилл-2027",h1,out _),"wrong password");
Check(!PasswordHash.Verify(h1,h1,out _),"hashed credential not accepted as password");
Check(!PasswordHash.Verify("anything","pbkdf2$999999999$x$y",out _),"reject malformed hash");
var old=Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes("legacy-pass"))).ToLowerInvariant();
Check(PasswordHash.Verify("legacy-pass",old,out legacy)&&legacy,"legacy validation and rehash marker");
Check(!PasswordHash.Verify("legacy-wrong",old,out _),"legacy wrong password");
Check(!PasswordHash.IsValidNewPassword("short"),"minimum password length");
Check(PasswordHash.IsValidNewPassword(p),"valid Unicode new password");
Check(SecurityRules.IsEditorName("regal_coords_01"),"valid editor filename");
Check(!SecurityRules.IsEditorName("../file")&&!SecurityRules.IsEditorName("a/b")&&!SecurityRules.IsEditorName(""),"reject path-like and empty filename");
Check(SecurityRules.IsDevAllowed(true,0,9),"explicit director dev permission");
Check(!SecurityRules.IsDevAllowed(false,0,9)&&!SecurityRules.IsDevAllowed(true,1,9)&&!SecurityRules.IsDevAllowed(true,0,0),"deny other dev requests");
Check(SecurityRules.ValidRegistration("example","RegalPass2026","test@example.invalid"),"valid registration");
Check(!SecurityRules.ValidRegistration("x","short","bad-email"),"invalid registration");
Check(BalanceRules.TryChange(10, -5,out var x)&&x==5,"debit");
Check(!BalanceRules.TryChange(10,-11,out _),"insufficient");
Check(!BalanceRules.TryChange(int.MaxValue,1,out _),"database int overflow");
Check(BalanceRules.TryTransfer(100,50,20,out var a,out var b)&&a==80&&b==70,"conserved transfer");
Check(!BalanceRules.TryTransfer(100,50,0,out _,out _)&&!BalanceRules.TryTransfer(100,50,-1,out _,out _),"positive transfer only");
Check(!BalanceRules.TryTransfer(100,int.MaxValue,1,out _,out _),"destination overflow");
var now=DateTime.UtcNow;
for(int n=0;n<6;n++) Check(AttemptLimiter.TryAcquire("test", "127.0.0.9", "testacct", now), "rate limit allow " + n);
Check(!AttemptLimiter.TryAcquire("test", "127.0.0.9", "testacct", now), "rate limit blocked");
Check(!AttemptLimiter.TryAcquire("test", "127.0.0.8", "testacct", now), "account limiter crosses addresses");
Check(AttemptLimiter.TryAcquire("test", "127.0.0.9", "testacct", now.AddMinutes(2)), "rate limit expires");
Check(SecurityRules.ValidRegistration("example","RegalPass2026",new string('a',64)+"@"+new string('b',31)+".com"),"100 character email accepted");
Check(!SecurityRules.ValidRegistration("example","RegalPass2026",new string('a',64)+"@"+new string('b',32)+".com"),"email longer than database column rejected");
Check(SecurityRules.ValidCharacterSelection(123,0) && SecurityRules.ValidCharacterSelection(123,1) && SecurityRules.ValidCharacterSelection(123,2),"valid spawn ids");
Check(!SecurityRules.ValidCharacterSelection(-1,0) && !SecurityRules.ValidCharacterSelection(123,-1) && !SecurityRules.ValidCharacterSelection(123,3),"invalid char or spawn rejected");
var queue = new NeptuneEvo.Database.LatestWrites<int, int>();
queue.Put(1,10);
var first = queue.Snapshot().Single();
Check(queue.Count == 1 && first.Value == 10,"snapshot retains uncommitted write");
queue.Put(1,11);
Check(!queue.Acknowledge(first),"acknowledging old write preserves newer change");
Check(queue.TryPeek(1,out var latest) && latest.Value == 11,"newest value remains queued");
Check(queue.Acknowledge(latest) && queue.Count == 0,"ack exact committed write");
queue.Put(2,-1);
Check(!queue.Put(2,5,old=>old!=-1),"terminal delete cannot be overwritten by stale update");
Check(queue.TryPeek(2,out var delete) && delete.Value == -1,"delete remains pending");
Parallel.For(1000,2000,i=>queue.Put(i,i));
Check(queue.Count == 1001,"concurrent enqueue retains all keys");
var requestGate = new RequestGate<int>();
int entered=0;
Parallel.For(0,1000,_=>{if(requestGate.TryEnter(7)) Interlocked.Increment(ref entered);});
Check(entered==1,"one concurrent request per character");
requestGate.Exit(7);
Check(requestGate.TryEnter(7),"gate releases for subsequent request");
var fifo = new NeptuneEvo.Database.RetryFifo<int>();
fifo.Add(1);fifo.Add(2);
Check(!await fifo.DrainAsync(_=>Task.FromResult(false)) && fifo.Count == 2,"failed FIFO head retained with order");
var persisted = new List<int>();
Check(!await fifo.DrainAsync(x=>{persisted.Add(x);return Task.FromResult(true);},1)&&fifo.Count==1,"bounded FIFO drain retains tail");
Check(await fifo.DrainAsync(x=>{persisted.Add(x);return Task.FromResult(true);})&&persisted.SequenceEqual(new[]{1,2}),"FIFO retries in order");
fifo.Add(3);bool thrown=false;
try { await fifo.DrainAsync(_=>throw new InvalidOperationException()); } catch(InvalidOperationException) { thrown=true; }
Check(thrown && fifo.Count==1,"exception leaves FIFO head intact");
Check(await fifo.DrainAsync(_=>Task.FromResult(true)), "FIFO unlocked after exception");
Parallel.For(0,1000,i=>fifo.Add(i));
Check(fifo.Count==1000,"thread-safe enqueue");
int drained=0;
await Task.WhenAll(Enumerable.Range(0,3).Select(_=>fifo.DrainAsync(x=>{Interlocked.Increment(ref drained);return Task.FromResult(true);})));
Check(drained==1000 && fifo.Count==0,"concurrent drain never acknowledges same item twice");
int polls=0;
Check(!await NeptuneEvo.Database.ShutdownDrain.WaitAsync(()=>false,()=>{polls++;return Task.CompletedTask;},4)&&polls==3,"shutdown bounded retry refuses pending work");
int reads=0;
Check(await NeptuneEvo.Database.ShutdownDrain.WaitAsync(()=>++reads>=2,()=>Task.CompletedTask,4)&&reads==3,"shutdown requires two quiet observations");
Check(!await NeptuneEvo.Database.ShutdownDrain.WaitAsync(()=>throw new Exception(),()=>Task.CompletedTask,3),"inspection error does not permit restart");
Check(SecurityRules.ValidPhonePayload("текст",0),"ordinary phone text accepted");
Check(!SecurityRules.ValidPhonePayload(new string('x',1025),0),"oversize SMS rejected");
Check(SecurityRules.ValidPhonePayload("[120.5,-12.1]",1),"coordinate payload accepted");
Check(!SecurityRules.ValidPhonePayload("[120,100,2]",1)&&!SecurityRules.ValidPhonePayload("[1e999,2]",1)&&!SecurityRules.ValidPhonePayload("bad",1),"invalid map payload rejected");
Check(!SecurityRules.ValidPhonePayload("https://example.invalid/photo.png",2),"unconfigured external image rejected");
var tokenA=RememberToken.Generate(); var tokenB=RememberToken.Generate();
Check(tokenA.Length==43 && tokenA!=tokenB,"remember token random 256-bit encoding");
Check(RememberToken.TryDigest(tokenA,"social","device",out var tokenHash)&&RememberToken.IsDigest(tokenHash)&&!tokenHash.Contains(tokenA),"only prefixed digest stored");
Check(RememberToken.TryDigest(tokenA,"social","device",out var sameHash)&&sameHash==tokenHash,"same device matches digest");
Check(RememberToken.TryDigest(tokenA,"social","other",out var otherHash)&&tokenHash!=otherHash,"wrong device changes digest");
Check(RememberToken.TryDigest(tokenA,"other","device",out var otherSocial)&&tokenHash!=otherSocial,"wrong social identity changes digest");
Check(!RememberToken.TryDigest(tokenA,"NONE","device",out _)&&!RememberToken.TryDigest("not-a-token","social","device",out _),"refuse missing identity or malformed token");
Check(!RememberToken.IsDigest(new string('0',64)),"legacy deterministic hashes rejected");
var proofClock = DateTime.UtcNow;
var fakeMail = new FakeMail();
var proofs = new NeptuneEvo.Accounts.Email.MailChallenges<string>(fakeMail, () => proofClock);
var owner = new object(); var other = new object();
Check(await proofs.Send(owner,"register","valid@example.invalid","prepared-hash"),"proof sent through configured fake transport");
var code = fakeMail.LastCode;
Check(code.Length == 8 && code.All(char.IsDigit),"eight digit cryptographic mail code");
Check(!proofs.TryConsume(other,"register",code,out _) && !proofs.TryConsume(owner,"recovery",code,out _),"proof bound to session and purpose");
Check(proofs.TryConsume(owner,"register",code,out var payload) && payload == "prepared-hash","valid code consumes correct payload");
Check(!proofs.TryConsume(owner,"register",code,out _),"code replay rejected");
Check(await proofs.Send(owner,"recover","valid@example.invalid","old-hash"),"new recovery proof");
code=fakeMail.LastCode; proofClock=proofClock.AddMinutes(16);
Check(!proofs.TryConsume(owner,"recover",code,out _),"expired proof rejected");
Check(await proofs.Send(owner,"recover","valid@example.invalid","old-hash"),"renewed recovery proof");
code=fakeMail.LastCode;
for(int i=0;i<5;i++) Check(!proofs.TryConsume(owner,"recover",code=="00000000"?"11111111":"00000000",out _),"wrong code denied");
Check(!proofs.TryConsume(owner,"recover",code,out _),"attempt limit invalidates proof");
fakeMail.Accept=false;
Check(!await proofs.Send(owner,"register","valid@example.invalid","payload") && !proofs.TryConsume(owner,"register",fakeMail.LastCode,out _),"failed delivery never enables confirmation");
fakeMail.Accept=true;
Check(await proofs.Send(owner,"register","valid@example.invalid","payload"),"proof issued again");
code=fakeMail.LastCode;
var consumed=0;
Parallel.For(0,20,_=>{if(proofs.TryConsume(owner,"register",code,out var ignored)) Interlocked.Increment(ref consumed);});
Check(consumed==1,"concurrent code redemption exactly once");
fakeMail.Configured=false;
Check(!await proofs.Send(owner,"register","valid@example.invalid","payload"),"unconfigured transport fails closed");
var config = new Dictionary<string,string> {
 ["REGAL_SMTP_HOST"]="relay.example.invalid", ["REGAL_SMTP_PORT"]="587", ["REGAL_SMTP_USER"]="test",
 ["REGAL_SMTP_PASSWORD"]="test-secret", ["REGAL_SMTP_FROM"]="noreply@example.invalid"
};
var configuredTransport = new NeptuneEvo.Accounts.Email.SmtpMailTransport(name=>config.GetValueOrDefault(name));
Check(configuredTransport.Configured,"complete explicit SMTP config accepted without network");
config.Remove("REGAL_SMTP_PASSWORD");
Check(!new NeptuneEvo.Accounts.Email.SmtpMailTransport(name=>config.GetValueOrDefault(name)).Configured,"missing SMTP credentials fail closed");
Check(!NeptuneEvo.Accounts.Email.SmtpMailTransport.ValidAddress("Other <mail@example.invalid>"),"display-name injection rejected");
fakeMail.Configured=true;
Check(await proofs.Send(owner,"register","valid@example.invalid","first"),"resend first proof");
var firstCode=fakeMail.LastCode;
Check(await proofs.Send(owner,"register","valid@example.invalid","second"),"resend second proof");
var secondCode=fakeMail.LastCode;
if(firstCode!=secondCode) Check(!proofs.TryConsume(owner,"register",firstCode,out _),"superseded proof rejected");
Check(proofs.TryConsume(owner,"register",secondCode,out var replacementPayload)&&replacementPayload=="second","only latest delivery redeems latest payload");
Check(await proofs.Send(owner,"register","valid@example.invalid","cancelled"),"disconnect proof created");
code=fakeMail.LastCode;
proofs.Remove(owner);
Check(!proofs.TryConsume(owner,"register",code,out _),"disconnect invalidates pending code");
Check(BalanceRules.TryAuctionCharge(100,out var bidTotal)&&bidTotal==101,"auction fee calculated safely");
Check(!BalanceRules.TryAuctionCharge(int.MaxValue,out _)&&!BalanceRules.TryAuctionCharge(0,out _)&&!BalanceRules.TryAuctionCharge(-1,out _),"auction rejects overflowing and nonpositive stakes");
Check(BalanceRules.TryMultiply(100,10,out var exchanged)&&exchanged==1000,"positive exchange multiplication");
Check(!BalanceRules.TryMultiply(int.MaxValue,10,out _)&&!BalanceRules.TryMultiply(-1,10,out _)&&!BalanceRules.TryMultiply(10,0,out _),"exchange rejects overflow and invalid inputs");
Check(NeptuneEvo.MoneySystem.SapperRules.ValidStake(10)&&NeptuneEvo.MoneySystem.SapperRules.ValidStake(5000),"Sapper accepts stake boundaries");
Check(!NeptuneEvo.MoneySystem.SapperRules.ValidStake(-1)&&!NeptuneEvo.MoneySystem.SapperRules.ValidStake(5001),"Sapper rejects invalid wager");
Check(NeptuneEvo.MoneySystem.SapperRules.Payout(15,1)==17 && NeptuneEvo.MoneySystem.SapperRules.Payout(5000,7)==15000,"Sapper integer payout matches UI");
var board=NeptuneEvo.MoneySystem.SapperRules.NewBoard();
Check(board.Length==7 && board.All(c=>c>='0'&&c<='4'),"server board has seven valid mines");
Check(NeptuneEvo.MoneySystem.SapperRules.TryPick("0123401",0,0,1,out var mine,out var lost)&&mine==0&&!lost,"safe ordered cell");
Check(NeptuneEvo.MoneySystem.SapperRules.TryPick("0123401",0,0,0,out _,out var mined)&&mined,"mine detected by server");
Check(!NeptuneEvo.MoneySystem.SapperRules.TryPick("0123401",0,1,1,out _,out _)&&!NeptuneEvo.MoneySystem.SapperRules.TryPick("0123401",0,0,5,out _,out _),"invalid cell and skipped row denied");
Check(InventoryMoveRules.IsLocation("inventory")&&!InventoryMoveRules.IsLocation("with_trade")&&!InventoryMoveRules.IsLocation("warehouse_1")&&!InventoryMoveRules.IsLocation(null),"inventory location whitelist");
Check(InventoryMoveRules.Slot(34,35)&&!InventoryMoveRules.Slot(35,35)&&!InventoryMoveRules.Slot(-1,35)&&!InventoryMoveRules.Slot(int.MaxValue,int.MaxValue),"inventory bounded slots");
Check(InventoryMoveRules.Slot(99,100)&&!InventoryMoveRules.Slot(100,100),"expanded inventory last real slot bounds");
Check(InventoryMoveRules.EquipRoute("accessories","inventory")&&InventoryMoveRules.EquipRoute("inventory","fastSlots")&&!InventoryMoveRules.EquipRoute("other","accessories")&&!InventoryMoveRules.EquipRoute("fastSlots","backpack"),"equipment only through inventory");
Check(InventoryMoveRules.CanSplit(10,4,6,20,true),"valid partial stack move");
Check(!InventoryMoveRules.CanSplit(10,4,-1,20,true)&&!InventoryMoveRules.CanSplit(10,4,0,20,true),"negative and zero split rejected");
Check(!InventoryMoveRules.CanSplit(10,4,11,20,true)&&!InventoryMoveRules.CanSplit(10,15,6,20,true),"source and destination capacity enforced");
Check(!InventoryMoveRules.CanSplit(10,0,int.MaxValue,20,true)&&!InventoryMoveRules.CanSplit(int.MaxValue,int.MaxValue,1,int.MaxValue,true),"split overflow rejected");
Check(!InventoryMoveRules.CanSplit(10,4,1,20,false)&&!InventoryMoveRules.CanSplit(1,0,1,1,true),"different metadata and singleton split denied");
Check(InventoryMoveRules.Merge(4,5,10,true,out var mergedCount,out var remainderCount)&&mergedCount==9&&remainderCount==0,"whole stack merge conserves count");
Check(InventoryMoveRules.Merge(7,8,10,true,out mergedCount,out remainderCount)&&mergedCount==10&&remainderCount==5,"whole merge preserves overflow remainder");
Check(!InventoryMoveRules.Merge(7,8,10,false,out _,out _),"different metadata does not merge");
Check(InventoryBatchPlanner.TryAllocate(new[]{(0,10,true),(1,3,false),(2,10,true)},12,true,out var batchPlan)&&batchPlan.SequenceEqual(new[]{(1,3),(0,9)}),"batch fills matching stack then empty slot");
Check(!InventoryBatchPlanner.TryAllocate(new[]{(0,2,false),(1,3,true)},6,true,out batchPlan)&&batchPlan.Count==0,"insufficient capacity has no partial plan");
Check(InventoryBatchPlanner.TryAllocate(new[]{(0,10,false),(1,10,true)},5,false,out batchPlan)&&batchPlan.SequenceEqual(new[]{(1,5)}),"explicit split uses empty slot only");
Check(!InventoryBatchPlanner.TryAllocate(new[]{(0,10,true),(0,10,true)},15,true,out _),"duplicate slot cannot amplify capacity");
Check(!InventoryBatchPlanner.TryAllocate(new[]{(-1,10,true)},5,true,out _)&&!InventoryBatchPlanner.TryAllocate(new[]{(0,10,true)},0,true,out _),"invalid capacity request rejected");
Check(!InventoryBatchPlanner.TryAllocate(new[]{(0,10,true),(1,10,true)},int.MaxValue,true,out batchPlan)&&batchPlan.Count==0,"large count fails closed without partial allocations");
Check(InventoryBatchPlanner.AllowedQuantity(100,30)==30&&InventoryBatchPlanner.AllowedQuantity(10,30)==0,"carrying limit returns allowed quantity, not excess");
Check(InventoryBatchPlanner.AllowedQuantity(1,0)==-1&&InventoryBatchPlanner.AllowedQuantity(1,-1)==-1&&InventoryBatchPlanner.AllowedQuantity(0,20)==-1,"invalid and exhausted carrying limit fails closed");
Check(NeptuneEvo.Core.RentRequestRules.TryBasePrice(100, 8, false, 8, 9, true, out int rentBase) && rentBase==800,"public rental 8 hours and palette boundary");
Check(NeptuneEvo.Core.RentRequestRules.TryBasePrice(0, 1, true, 0, 9, true, out rentBase) && rentBase==0,"configured free mower remains free");
foreach(int hour in new[]{int.MinValue,-1,0,9,int.MaxValue})
    Check(!NeptuneEvo.Core.RentRequestRules.TryBasePrice(100,hour,false,0,9,true,out _),"invalid duration refused");
Check(!NeptuneEvo.Core.RentRequestRules.TryBasePrice(100,2,true,0,9,true,out _),"work rental must remain one hour");
foreach(int color in new[]{int.MinValue,-1,9,int.MaxValue})
    Check(!NeptuneEvo.Core.RentRequestRules.TryBasePrice(100,1,false,color,9,true,out _),"invalid palette index refused");
Check(!NeptuneEvo.Core.RentRequestRules.TryBasePrice(100,1,false,0,9,false,out _),"foreign catalogue rejected");
Check(!NeptuneEvo.Core.RentRequestRules.TryBasePrice(-1,1,false,0,9,true,out _),"negative configuration refused");
Check(!NeptuneEvo.Core.RentRequestRules.TryBasePrice(int.MaxValue,8,false,0,9,true,out _),"overflow before tariff refused");
Check(!NeptuneEvo.Core.RentRequestRules.TryBasePrice(int.MaxValue,1,false,0,9,true,out _),"overflow after max rate refused");

// Compare every VIP and level boundary against the pre-existing C# tariff.
int LegacyRentalPrice(int vip,int level,int amount)
{
    double[] discount={1,.9,.85,.8,.75,.75};
    int afterVip=Convert.ToInt32(amount*discount[vip]);
    double multiplier=level<=2?1:level<=4?1.5:level<=6?2:level<=9?4.5:level<=19?6:8;
    return Convert.ToInt32(afterVip*multiplier);
}
int quoteChecks=0;
foreach(int vip in Enumerable.Range(0,6))
foreach(int level in new[]{0,2,3,4,5,6,7,9,10,19,20})
foreach(int hourly in new[]{0,1,5,15,150,666,2050})
{
    if(!NeptuneEvo.Core.RentRequestRules.TryBuildQuotes(hourly,false,vip,level,out var table)||table.Length!=8)
        throw new Exception("Invalid rental quote table");
    for(int hour=1;hour<=8;hour++){
        if(table[hour-1]!=LegacyRentalPrice(vip,level,hourly*hour))
            throw new Exception($"Rental tariff changed: {vip}/{level}/{hourly}/{hour}");
        quoteChecks++;
    }
}
Check(NeptuneEvo.Core.RentRequestRules.TryBuildQuotes(150,false,1,3,out var vipQuote)&&vipQuote[0]==202&&vipQuote[1]==405,"exact 202 midpoint and $405 regression");
Check(NeptuneEvo.Core.RentRequestRules.TryBuildQuotes(0,true,0,1,out var mowerQuote)&&mowerQuote.SequenceEqual(new[]{0}),"free mower exact one-hour quote");
Check(!NeptuneEvo.Core.RentRequestRules.TryBuildQuotes(-1,false,0,1,out _)&&!NeptuneEvo.Core.RentRequestRules.TryBuildQuotes(int.MaxValue,false,0,1,out _),"invalid or overflowing catalogue produces no quote");
Console.WriteLine($"{quoteChecks} exact VIP/level/duration quote checks passed.");
// Production invitation scope, without a GTA runtime.
var inviteNow=new DateTime(2027,1,3,1,0,0,DateTimeKind.Utc);
var issuerEntity=new object();var issuerAccount=new object();var issuerCharacter=new object();var issuerSession=new object();
var guestEntity=new object();var guestAccount=new object();var guestCharacter=new object();var guestSession=new object();
var inviter=new NeptuneEvo.Organizations.Models.FamilyInviteActor(100,issuerEntity,issuerAccount,issuerCharacter,issuerSession);
var guest=new NeptuneEvo.Organizations.Models.FamilyInviteActor(200,guestEntity,guestAccount,guestCharacter,guestSession);
var sameGuest=new NeptuneEvo.Organizations.Models.FamilyInviteActor(200,guestEntity,guestAccount,guestCharacter,guestSession);
var changedGuest=new NeptuneEvo.Organizations.Models.FamilyInviteActor(200,guestEntity,guestAccount,new object(),guestSession);
var changedInviter=new NeptuneEvo.Organizations.Models.FamilyInviteActor(100,issuerEntity,issuerAccount,issuerCharacter,new object());
var familyRef=new object();var membershipRef=new object();
var offer1=new NeptuneEvo.Organizations.Models.FamilyInviteScope(inviter,guest,17,familyRef,membershipRef,inviteNow);
var offer2=new NeptuneEvo.Organizations.Models.FamilyInviteScope(inviter,guest,18,new object(),new object(),inviteNow);
var inviteSlot=new NeptuneEvo.Organizations.Models.FamilyInviteSlot();inviteSlot.Replace(offer1);inviteSlot.Replace(offer2);
Check(offer1.Token!=offer2.Token&&!inviteSlot.TryTake(offer1.Token,sameGuest,inviteNow,out _),"superseded family invite cannot consume replacement");
Check(!inviteSlot.TryTake(offer2.Token,changedGuest,inviteNow,out _),"changed recipient character cannot consume invite");
Check(!inviteSlot.TryTake(offer2.Token,inviter,inviteNow,out _),"wrong player cannot consume invite");
Check(inviteSlot.TryTake(offer2.Token,sameGuest,inviteNow,out var acceptedInvite)&&ReferenceEquals(acceptedInvite,offer2)&&acceptedInvite.OrganizationId==18,"exact current family invite consumed once");
Check(!inviteSlot.TryTake(offer2.Token,guest,inviteNow,out _),"replay of family invitation denied");
Check(offer1.MatchesInviter(inviter)&&!offer1.MatchesInviter(changedInviter)&&offer1.MatchesRecipient(sameGuest)&&!offer1.MatchesRecipient(changedGuest),"inviter and recipient sessions pinned");
inviteSlot.Replace(offer1);Check(!inviteSlot.TryTake(offer1.Token,guest,inviteNow.AddMinutes(2),out _),"family invite expires at exact two minute boundary");
Check(!inviteSlot.TryTake(offer1.Token,guest,inviteNow.AddMinutes(1),out _),"expired token cannot be revived after clock reversal");
Console.WriteLine($"{passed} checks passed");

sealed class FakeMail : NeptuneEvo.Accounts.Email.IMailTransport {
 public bool Configured {get;set;}=true;
 public bool Accept {get;set;}=true;
 public string LastCode {get;private set;}="";
 public Task<bool> SendCode(string email,string purpose,string code) { LastCode=code;return Task.FromResult(Accept); }
}
