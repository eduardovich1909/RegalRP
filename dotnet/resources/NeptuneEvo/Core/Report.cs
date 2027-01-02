using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using Redage.SDK;
using Database;
using LinqToDB;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Functions;
using NeptuneEvo.Accounts;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Character;
using Newtonsoft.Json;

namespace NeptuneEvo.Core
{
    class ReportSys : Script
    {
        private static readonly nLog Log = new nLog("Core.Report");
        private static readonly object Gate = new object();
        private static readonly HashSet<int> Creating = new HashSet<int>();
        private static readonly ConditionalWeakTable<SessionData, ReportReadGate> ReadGates =
            new ConditionalWeakTable<SessionData, ReportReadGate>();
        public class Report
        {
            public int ID { get; set; }
            public int? AuthorUuid { get; set; }
            public string Author { get; set; }
            public string Question { get; set; }
            public DateTime OpenedDate { get; set; }
            public bool Status { get; set; }
            public int ClaimedUuid { get; set; }
            public SessionData ClaimedSession { get; set; }
            public ExtPlayer ClaimedPlayer { get; set; }
        }
        public static Dictionary<int, Report> Reports = new Dictionary<int, Report>();
        private static bool Ready;
        private static bool Current(ExtPlayer player,int actor)
        {
            if(player==null||!player.Exists||actor<=0)return false;
            var c=player.GetCharacterData();var s=player.GetSessionData();
            return c!=null&&s!=null&&player.GetAccountData()!=null&&s.IsConnect&&s.LoggedIn&&c.IsSpawned&&c.UUID==actor
                &&ReferenceEquals(Main.GetPlayerByUUID(actor),player);
        }
        private static bool Staff(ExtPlayer player,int actor)
        {
            return Current(player,actor)&&ReportAccessRules.Staff(true,player.GetCharacterData().AdminLVL,Main.ServerSettings.MinAdminLvlReport);
        }
        private static bool Owns(ExtPlayer player,int actor,Report r)=>
            player!=null&&ReportAccessRules.Owns(actor,r.ClaimedUuid,player.GetSessionData(),r.ClaimedSession,ReferenceEquals(r.ClaimedPlayer,player));
        private static void Release(Report r){r.ClaimedUuid=0;r.ClaimedSession=null;r.ClaimedPlayer=null;}
        private static void PruneClaims()
        {
            foreach(var r in Reports.Values)
                if(r.ClaimedUuid!=0&&(!Staff(r.ClaimedPlayer,r.ClaimedUuid)||!Owns(r.ClaimedPlayer,r.ClaimedUuid,r)))Release(r);
        }
        // Legacy name-only rows are visible to authorized staff for resolution,
        // but no guessed identity is assigned and no online target is inferred.
        private static ExtPlayer Target(Report r)=>r.AuthorUuid.HasValue?Main.GetPlayerByUUID(r.AuthorUuid.Value):null;
        private static bool TargetAllowed(ExtPlayer player,Report r)
        {
            var t=Target(r);
            return t!=null&&t!=player&&Current(t,r.AuthorUuid.Value)&&
                ReportAccessRules.Target(r.AuthorUuid.HasValue,true,player.GetCharacterData().AdminLVL,t.GetCharacterData().AdminLVL)&&
                !(t.GetCharacterData().AdminLVL>player.GetCharacterData().AdminLVL&&t.GetCharacterData().ConfigData?.AdminOption?.HideMe==true);
        }
        public static void Init()
        {
            try
            {
                using var db=new ServerBD("MainDB");
                var rows=db.Questions.Where(q=>q.Status==0).ToList();
                lock(Gate)
                {
                    Reports=rows.ToDictionary(q=>checked((int)q.ID),q=>new Report{
                        ID=checked((int)q.ID),AuthorUuid=q.AuthorUuid,Author=q.Author,Question=q.Question,
                        OpenedDate=q.Opened,Status=false});
                    Ready=true;
                }
            }
            catch(Exception e){Log.Write($"Report initialization failed: {e.GetType().Name}");}
        }
        public static bool HasOpen(ExtPlayer player)
        {
            int id=player.GetCharacterData()?.UUID??0;
            lock(Gate)return !Ready||id<=0||Creating.Contains(id)||Reports.Values.Any(r=>r.AuthorUuid==id);
        }
        public static void onAdminLoad(ExtPlayer player) { }
        public static void OnAdminDisconnect(ExtPlayer player)
        {
            lock(Gate)foreach(var r in Reports.Values.Where(r=>ReferenceEquals(r.ClaimedPlayer,player)))Release(r);
        }
        public static void onAdminUnLoad(ExtPlayer player){OnAdminDisconnect(player);Trigger.ClientEvent(player,"client.regal.reports.invalidate");}

        [RemoteEvent("server.regal.reports.load")]
        public static void Load(ExtPlayer player,int actor,int request)
        {
            if(request<=0||!Current(player,actor))return;
            var session=player.GetSessionData();
            var read=ReadGates.GetValue(session,_=>new ReportReadGate());
            lock(Gate)if(!Ready||!read.TryStart(Environment.TickCount64))return;
            try
            {
                // Persistent own replies are read off the game thread. The
                // actor/session and live staff rank are checked again before
                // a snapshot can leave the server.
                Trigger.SetTask(async () =>
                {
                    try
                    {
                        await using var db=new ServerBD("MainDB");
                        var rows=await db.Questions.Where(q=>q.AuthorUuid==actor).OrderByDescending(q=>q.ID).Take(10).ToListAsync();
                        var own=rows.Select(q=>new {
                            id=q.ID,question=q.Question,opened=q.Opened.ToString("s"),closed=q.Status==1,
                            answer=q.Status==1?q.Response:null,respondent=q.Status==1?q.Respondent:null
                        }).ToArray();
                        Trigger.SetMainTask(()=>
                        {
                            try
                            {
                                lock(Gate)
                                {
                                    if(!Ready||!Current(player,actor)||!ReferenceEquals(session,player.GetSessionData()))return;
                                    PruneClaims();
                                    bool staff=Staff(player,actor);
                                    var queue=staff?Reports.Values.OrderBy(r=>r.OpenedDate).Take(250).Select(r=>new {
                                        id=r.ID,author=r.Author,question=r.Question,opened=r.OpenedDate.ToString("s"),
                                        claimed=r.ClaimedUuid!=0,mine=Owns(player,actor,r),
                                        owner=OwnerName(player,r),
                                        teleport=Owns(player,actor,r)&&TargetAllowed(player,r)&&CommandsAccess.CanUseCmd(player,AdminCommands.Tp,notify:false),
                                        spectate=Owns(player,actor,r)&&TargetAllowed(player,r)&&CommandsAccess.CanUseCmd(player,AdminCommands.Sp,notify:false)
                                    }).ToArray():null;
                                    if(!Current(player,actor)||!ReferenceEquals(session,player.GetSessionData())||staff!=Staff(player,actor))return;
                                    Trigger.ClientEvent(player,"client.regal.reports.result",actor,request,JsonConvert.SerializeObject(new{staff,queue,own}));
                                }
                            }
                            catch(Exception e){Log.Write($"Report publication failed: {e.GetType().Name}");}
                            finally{read.Complete();}
                        });
                    }
                    catch(Exception e){read.Complete();Log.Write($"Report snapshot failed: {e.GetType().Name}");}
                });
            }
            catch(Exception e){read.Complete();Log.Write($"Report snapshot scheduling failed: {e.GetType().Name}");}
        }
        private static string OwnerName(ExtPlayer observer,Report r)
        {
            var owner=r.ClaimedPlayer;
            if(owner==null)return "";
            var c=owner.GetCharacterData();
            if(c==null)return "";
            if(c.AdminLVL>observer.GetCharacterData().AdminLVL&&c.ConfigData?.AdminOption?.HideMe==true)return "Администратор";
            return owner.Name;
        }
        [RemoteEvent("server.regal.reports.action")]
        public static void Action(ExtPlayer player,int actor,int id,string action,string answer)
        {
            if(!Staff(player,actor)||id<=0)return;
            try
            {
                lock(Gate)
                {
                    if(!Ready||!Staff(player,actor))return;
                    PruneClaims();
                    if(!Reports.TryGetValue(id,out var r)||r.Status)return;
                    switch(action)
                    {
                        case "claim":
                            if(!ReportAccessRules.CanClaim(Staff(player,actor),r.ClaimedUuid,Reports.Values.Any(x=>Owns(player,actor,x))))return;
                            r.ClaimedUuid=actor;r.ClaimedSession=player.GetSessionData();r.ClaimedPlayer=player;return;
                        case "release":
                            if(Owns(player,actor,r))Release(r);return;
                        case "reply":
                            if(Owns(player,actor,r))Close(player,actor,r,answer);return;
                        case "tp":
                            if(Owns(player,actor,r)&&TargetAllowed(player,r)&&CommandsAccess.CanUseCmd(player,AdminCommands.Tp))
                                Commands.CMD_teleport(player,Target(r).Value);
                            return;
                        case "sp":
                            if(Owns(player,actor,r)&&TargetAllowed(player,r)&&CommandsAccess.CanUseCmd(player,AdminCommands.Sp))
                                AdminSP.Spectate(player,Target(r).Value);
                            return;
                    }
                }
            }
            catch(Exception e){Log.Write($"Report action failed: {e.GetType().Name}");}
        }
        // Old clients cannot send a toggle or arbitrary action. Only the scoped
        // explicit F2 actions above may mutate the queue.
        [RemoteEvent("takereport")] public static void ReportTake(ExtPlayer player,int id) { }
        [RemoteEvent("funcreport")] public static void ReportFunc(ExtPlayer player,int id,string action) { }
        [RemoteEvent("sendreport")] public static void ReportSend(ExtPlayer player,int id,string answer) { }

        private static void Close(ExtPlayer player,int actor,Report r,string answer)
        {
            if(!Staff(player,actor)||!Owns(player,actor,r)||!ReportAccessRules.ValidAnswer(answer))return;
            string response=Main.BlockSymbols(answer.Trim());
            if(!ReportAccessRules.ValidAnswer(response))return;
            uint repID=(uint)r.ID;
            DateTime now=DateTime.Now;
            using(var db=new ServerBD("MainDB"))
            {
                // SQL CAS is atomic; do not publish a response or remove a row
                // until the same exact open report has been durably closed.
                if(db.Questions.Where(v => v.ID == repID && v.Status == 0)
                    .Where(v=>v.AuthorUuid==r.AuthorUuid&&v.Question==r.Question)
                    .Set(v=>v.Respondent,player.Name).Set(v=>v.Response,response)
                    .Set(v=>v.Status,(sbyte)1).Set(v=>v.Closed,now).Update()!=1)
                {
                    if(db.Questions.Any(v=>v.ID==repID&&v.Status==1))Reports.Remove(r.ID);
                    return;
                }
            }
            r.Status=true;Reports.Remove(r.ID);
            var target=Target(r);
            if(target!=null&&Current(target,r.AuthorUuid.Value))
            {
                // HUD chat is a raw HTML sink; never send arbitrary report text there.
                Notify.Send(target,NotifyType.Info,NotifyPosition.BottomCenter,"Администрация ответила на ваше обращение: F2 → Репорты.",5000);
                Trigger.ClientEvent(target,"StartDangerButtonSound_client","sounds/icq.mp3");
            }
            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Ответ сохранён.",3000);
        }
        public static void AddReport(ExtPlayer player,string question,string name)
        {
            var c=player.GetCharacterData();var session=player.GetSessionData();
            if(c==null||session==null||!Current(player,c.UUID)||string.IsNullOrWhiteSpace(question)||question.Length<6||question.Length>150)return;
            int actor=c.UUID;string author=player.Name;question=Main.BlockSymbols(question.Trim());
            if(string.IsNullOrWhiteSpace(question)||question.Trim().Length<6||question.Length>150)return;
            lock(Gate)
            {
                if(HasOpen(player))return;
                Creating.Add(actor);
            }
            if(player.GetAccountData()?.VipLvl!=4)session.TimingsData.NextReport=DateTime.Now.AddMinutes(1);
            DateTime opened=DateTime.Now;
            Trigger.SetTask(async () =>
            {
                Report committed=null;bool created=false;
                try
                {
                    await using var db=new ServerBD("MainDB");
                    var existing=await db.Questions.Where(q=>q.AuthorUuid==actor&&q.Status==0).OrderBy(q=>q.ID).FirstOrDefaultAsync();
                    if(existing!=null)
                        committed=new Report{ID=checked((int)existing.ID),AuthorUuid=actor,Author=existing.Author,Question=existing.Question,OpenedDate=existing.Opened};
                    else
                    {
                        int id=await db.InsertWithInt32IdentityAsync(new Questions{
                            AuthorUuid=actor,Author=author,Question=question,Respondent="",Response="",Opened=opened,Closed=null,Status=0});
                        if(id>0){committed=new Report{ID=id,AuthorUuid=actor,Author=author,Question=question,OpenedDate=opened};created=true;}
                    }
                }
                catch(Exception e){Log.Write($"Report creation failed: {e.GetType().Name}");}
                Trigger.SetMainTask(()=>
                {
                    lock(Gate)
                    {
                        Creating.Remove(actor);
                        if(committed==null)
                        {
                            if(Current(player,actor)&&ReferenceEquals(session,player.GetSessionData()))Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Не удалось принять обращение. Повторите позже.",3000);
                            return;
                        }
                        if(!Reports.ContainsKey(committed.ID))Reports.Add(committed.ID,committed);
                    }
                    if(Current(player,actor)&&ReferenceEquals(session,player.GetSessionData()))
                        Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,created?$"Ваш вопрос #{committed.ID} принят.":$"У вас уже есть обращение #{committed.ID}.",5000);
                    if(!created)return;
                    foreach(var admin in Main.AllAdminsOnline.ToArray())
                    {
                        int uuid=admin.GetCharacterData()?.UUID??0;
                        if(!Staff(admin,uuid))continue;
                        Notify.Send(admin,NotifyType.Info,NotifyPosition.BottomCenter,"Поступил новый репорт.",3000);
                        Trigger.ClientEvent(admin,"StartDangerButtonSound_client","sounds/icq.mp3");
                    }
                });
            });
        }
    }
}
