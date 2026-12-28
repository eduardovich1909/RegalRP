using System;
using System.Collections.Generic;
using System.Linq;
using GTANetworkAPI;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Table.Models;
using NeptuneEvo.Table.Tasks.Models;
using NeptuneEvo.Table.Tasks.Player;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    internal static class EmsHeal
    {
        private static readonly EmsHealIntentStore Intents=new EmsHealIntentStore();
        private static readonly nLog Log=new nLog("EmsHeal");
        private static readonly object DraftGate=new object();
        private static readonly Dictionary<int,Draft> Drafts=new Dictionary<int,Draft>();
        private sealed class Draft
        {
            public Guid Token=Guid.NewGuid();public ExtPlayer Medic,Patient;public DateTime Expires;
            public object OA,OC,OS,PA,PC,PS;
            public bool Current()=>ReferenceEquals(Medic.GetAccountData(),OA)&&ReferenceEquals(Medic.GetCharacterData(),OC)&&ReferenceEquals(Medic.GetSessionData(),OS)&&
                ReferenceEquals(Patient.GetAccountData(),PA)&&ReferenceEquals(Patient.GetCharacterData(),PC)&&ReferenceEquals(Patient.GetSessionData(),PS);
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Лечение не выполнено: проверьте состояние персонажа, полномочия, место и наличные.",4000);
        private static bool Actor(ExtPlayer p,bool medic)
        {
            if(p==null)return false;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&c.IsSpawned&&c.IsAlive&&!s.DeathData.IsDying&&!s.DeathData.InDeath&&(!medic||!s.CuffedData.Cuffed)&&!s.CreatorData.Inside&&
                s.IsConnect&&s.BalanceWritesOpen&&a.Chars.Contains(c.UUID)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==c.UUID&&p.Name==s.Name&&c.DemorganTime<=0&&
                !a.PurchaseStateUncertain&&!c.PurchaseProgressUncertain&&!Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&!Admin.IsServerStoping&&
                s.ItemsTrade==null&&s.TradePropertyData==null&&s.SellItemData?.Seller==null&&s.SellItemData?.Buyer==null;
        }
        private static bool Available(ExtPlayer medic,ExtPlayer patient,FractionMemberData member,FractionData faction)
        {
            if(medic==null||patient==null||ReferenceEquals(medic,patient)||!Actor(medic,true)||!Actor(patient,false)||patient.Dimension!=medic.Dimension||!(medic.Position.DistanceTo(patient.Position)<=2))return false;
            var oc=medic.GetCharacterData();var pc=patient.GetCharacterData();var os=medic.GetSessionData();
            if(oc.UUID==pc.UUID||string.Equals(medic.GetAccountData().Login,patient.GetAccountData().Login,StringComparison.OrdinalIgnoreCase)||member==null||faction==null||
                !ReferenceEquals(medic.GetFractionMemberData(),member)||!ReferenceEquals(medic.GetFractionData(),faction)||member.Id!=faction.Id||member.UUID!=oc.UUID||member.Name!=medic.Name||
                Fractions.Manager.IsMembershipBlocked(oc.UUID)||!ReferenceEquals(Fractions.Manager.GetFractionMemberData(oc.UUID,member.Id),member)||Fractions.Manager.MembershipsFor(oc.UUID,medic.Name).Length!=1||
                !os.WorkData.OnDuty||pc.SurvivalStateUncertain||!SurvivalRuntime.ExactActor(patient.GetSessionData().SurvivalPlaytime)||!EmsHealRules.CanHeal(patient.Health)||
                faction.DefaultAccess.Contains(RankToAccess.Heal)!=EmsHealStore.DefaultLeaderGrant(member.Id)||!medic.IsFractionAccess(RankToAccess.Heal,false))return false;
            return true;
        }
        private sealed class Scope
        {
            public EmsHealMode Mode;
            public ExtVehicle Vehicle;
            public VehicleLocalData Local;
        }
        private static Scope CurrentScope(ExtPlayer medic,ExtPlayer patient)
        {
            bool both=NAPI.Player.IsPlayerInAnyVehicle(medic)&&NAPI.Player.IsPlayerInAnyVehicle(patient);
            if(both)
            {
                if(!ReferenceEquals(medic.Vehicle,patient.Vehicle)||!(medic.Vehicle is ExtVehicle veh)||!veh.Exists||veh.Dimension!=patient.Dimension)return null;
                var local=veh.GetVehicleLocalData();
                if(local==null||local.Access!=VehicleAccess.Fraction||local.Fraction!=(int)Fractions.Models.Fractions.EMS||
                    !EmsHealRules.ValidVehicleModel(veh.Model))return null;
                return new Scope{Mode=EmsHealRules.Mode(true,true,false),Vehicle=veh,Local=local};
            }
            var mp=medic.Position;var pp=patient.Position;
            return EmsHealRules.InHospital(mp.X,mp.Y,mp.Z,medic.Dimension)&&EmsHealRules.InHospital(pp.X,pp.Y,pp.Z,patient.Dimension)?
                new Scope{Mode=EmsHealRules.Mode(false,false,true)}:null;
        }
        private static EmsHealSnapshot Quote(ExtPlayer medic,ExtPlayer patient,FractionMemberData member,FractionData faction,int amount,Scope scope)=>
            new EmsHealSnapshot{Patient=patient.GetCharacterData().UUID,Medic=medic.GetCharacterData().UUID,PatientName=patient.Name,MedicName=medic.Name,
                PatientLogin=patient.GetAccountData().Login,MedicLogin=medic.GetAccountData().Login,FractionId=member.Id,Rank=member.Rank,DepartmentId=member.DepartmentId,DepartmentRank=member.DepartmentRank,
                Access=JsonConvert.SerializeObject(member.Access),Lock=JsonConvert.SerializeObject(member.Lock),RankAccess=JsonConvert.SerializeObject(faction.Ranks.ToDictionary(p=>p.Key,p=>p.Value.Access)),
                Departments=JsonConvert.SerializeObject(faction.Departments),Joined=member.Date,OnDuty=medic.GetSessionData().WorkData.OnDuty,
                Amount=amount,Minimum=Main.MinHealLimit,Maximum=Main.MaxHealLimit,Mode=scope.Mode,VehicleModel=scope.Vehicle?.Model??0};
        internal static void StartDraft(ExtPlayer medic,ExtPlayer patient)
        {
            try
            {
                lock(Fractions.Manager.MembershipGate)
                {
                    if(!Available(medic,patient,medic.GetFractionMemberData(),medic.GetFractionData())||CurrentScope(medic,patient)==null){Error(medic);return;}
                    var d=new Draft{Medic=medic,Patient=patient,OA=medic.GetAccountData(),OC=medic.GetCharacterData(),OS=medic.GetSessionData(),
                        PA=patient.GetAccountData(),PC=patient.GetCharacterData(),PS=patient.GetSessionData(),Expires=DateTime.UtcNow.AddMinutes(2)};
                    lock(DraftGate)
                    {
                        foreach(var k in Drafts.Where(x=>x.Value.Expires<=DateTime.UtcNow).Select(x=>x.Key).ToList())Drafts.Remove(k);
                        Drafts[medic.GetCharacterData().UUID]=d;
                    }
                    Trigger.ClientEvent(medic,"openInput","Предложить лечение",$"Цена ({Main.MinHealLimit}–{Main.MaxHealLimit} $)",4,"EmsHealDraft:"+d.Token.ToString("N"));
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(medic);}
        }
        internal static void DraftInput(ExtPlayer medic,string callback,string text)
        {
            try
            {
                var parts=callback.Split(':');var c=medic.GetCharacterData();
                if(parts.Length!=2||c==null||!Guid.TryParseExact(parts[1],"N",out var token))return;
                Draft d;
                lock(Fractions.Manager.MembershipGate)
                lock(DraftGate)
                {
                    if(!Drafts.TryGetValue(c.UUID,out d)||d.Token!=token||!ReferenceEquals(d.Medic,medic))return;
                    Drafts.Remove(c.UUID);
                    if(DateTime.UtcNow>=d.Expires||!d.Current()||!Available(medic,d.Patient,medic.GetFractionMemberData(),medic.GetFractionData()))
                    {Error(medic);return;}
                }
                if(!int.TryParse((text??"").Replace(".",""),out int amount)){Error(medic);return;}
                Offer(medic,d.Patient,amount,d.Current);
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(medic);}
        }
        internal static void Offer(ExtPlayer medic,ExtPlayer patient,int amount,Func<bool> sourceCurrent=null)
        {
            try
            {
                lock(Fractions.Manager.MembershipGate)
                {
                    var member=medic.GetFractionMemberData();var faction=medic.GetFractionData();
                    if((sourceCurrent!=null&&!sourceCurrent())||!Available(medic,patient,member,faction)){Error(medic);return;}
                    var scope=CurrentScope(medic,patient);if(scope==null){Error(medic);return;}
                    var q=Quote(medic,patient,member,faction,amount,scope);
                    var pc=patient.GetCharacterData();
                    if(!EmsHealStore.Valid(q)||pc.Money<amount){Error(medic);return;}
                    var intent=Intents.Issue(q,medic.GetAccountData(),medic.GetCharacterData(),medic.GetSessionData(),patient.GetAccountData(),pc,patient.GetSessionData(),member,faction,scope.Vehicle,scope.Local,DateTime.UtcNow);
                    if(intent==null){Error(medic);return;}
                    Trigger.ClientEvent(patient,"openDialog","EmsHeal:"+intent.Token.ToString("N"),$"Медик {medic.Name} предложил лечение за {MoneySystem.Wallet.Format(amount)}$. Согласиться?");
                    Notify.Send(medic,NotifyType.Info,NotifyPosition.BottomCenter,"Предложение о лечении отправлено.",3000);
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(medic);}
        }
        internal static void Confirm(ExtPlayer patient,Guid token,bool yes)
        {
            try
            {
                var pa=patient.GetAccountData();var pc=patient.GetCharacterData();var ps=patient.GetSessionData();
                if(pa==null||pc==null||ps==null)return;
                var intent=Intents.Take(pc.UUID,token,pa,pc,ps,DateTime.UtcNow);if(intent==null)return;
                ExtPlayer completedMedic=null;object completedOfficeSession=null,completedOfficeCharacter=null;EmsHealReceipt completedReceipt=null;
                lock(Fractions.Manager.MembershipGate)
                {
                    var medic=Main.GetPlayerByUUID(intent.Medic);if(medic==null)return;
                    var oa=medic.GetAccountData();var oc=medic.GetCharacterData();var os=medic.GetSessionData();var member=medic.GetFractionMemberData();var faction=medic.GetFractionData();
                    bool Current()
                    {
                        if(!Available(medic,patient,member,faction))return false;
                        var scope=CurrentScope(medic,patient);
                        return scope!=null&&intent.Matches(Quote(medic,patient,member,faction,intent.Amount,scope),oa,oc,os,pa,pc,ps,member,faction,scope.Vehicle,scope.Local,DateTime.UtcNow);
                    }
                    if(!Current()){Error(patient);return;}
                    if(!yes)
                    {
                        Notify.Send(patient,NotifyType.Info,NotifyPosition.BottomCenter,"Вы отказались от лечения.",3000);
                        Notify.Send(medic,NotifyType.Info,NotifyPosition.BottomCenter,"Игрок отказался от лечения.",3000);return;
                    }
                    if(!SurvivalRuntime.FlushBeforeConsume(patient)||!Current()){Error(patient);return;}
                    int first=Math.Min(pc.UUID,oc.UUID),second=Math.Max(pc.UUID,oc.UUID);
                    if(!Character.Load.Events.CharacterRequests.TryEnter(first)){Error(patient);return;}
                    try
                    {
                        if(!Character.Load.Events.CharacterRequests.TryEnter(second)){Error(patient);return;}
                        try
                        {
                            lock(string.CompareOrdinal(pa.Login,oa.Login)<0?pa:oa)
                            lock(string.CompareOrdinal(pa.Login,oa.Login)<0?oa:pa)
                            lock(pc.UUID<oc.UUID?pc:oc)
                            lock(pc.UUID<oc.UUID?oc:pc)
                            {
                                if(!Current()){Error(patient);return;}
                                var scope=CurrentScope(medic,patient);if(scope==null){Error(patient);return;}
                                var q=Quote(medic,patient,member,faction,intent.Amount,scope);
                                var status=NeptuneEvo.Database.Models.Money.CommitEmsHeal(medic,patient,q,token,Current,out var receipt);
                                if(status!=EmsHealStatus.Applied){Error(patient);return;}
                                completedMedic=medic;completedOfficeSession=os;completedOfficeCharacter=oc;completedReceipt=receipt;
                            }
                        }
                        finally{Character.Load.Events.CharacterRequests.Exit(second);}
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(first);}
                }
                if(completedReceipt!=null&&ReferenceEquals(patient.GetSessionData(),ps)&&ReferenceEquals(patient.GetCharacterData(),pc)&&
                    ReferenceEquals(completedMedic.GetSessionData(),completedOfficeSession)&&ReferenceEquals(completedMedic.GetCharacterData(),completedOfficeCharacter))
                    try{Publish(completedMedic,patient,completedReceipt);}catch(Exception e){Log.Write($"EMS heal effect: {e.GetType().Name}");}
            }
            catch(Exception e){Debugs.Repository.Exception(e);Error(patient);}
        }
        private static void Publish(ExtPlayer medic,ExtPlayer patient,EmsHealReceipt r)
        {
            Trigger.ClientEvent(patient,"client.charStore.Money",r.PatientAfter);
            Trigger.ClientEvent(medic,"client.charStore.Money",r.MedicAfter);
            Notify.Send(medic,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouHealSomeone,patient.Value),4000);
            Notify.Send(patient,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.SomeoneHealYou,medic.Value),4000);
            Trigger.ClientEvent(patient,"stopScreenEffect","PPFilter");
            GameLog.Money($"player({r.Patient})",$"player({r.Medic})",r.Amount,"payHeal");
            if(r.Mode==(int)EmsHealMode.Hospital)
            {
                BattlePass.Repository.UpdateReward(patient,15);
                BattlePass.Repository.UpdateReward(patient,98);
                medic.AddTableScore(TableTaskId.Item20);
            }
        }
    }
}
