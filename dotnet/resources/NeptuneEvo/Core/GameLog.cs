using MySqlConnector;
using NeptuneEvo.Fractions;
using NeptuneEvo.Database;
using Redage.SDK;
using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace NeptuneEvo.Core
{
    public class GameLog
    {
        private static readonly nLog Log = new nLog("Core.GameLog");
        private static readonly RetryFifo<LogStatement> CmdQueue = new RetryFifo<LogStatement>();
        public static readonly ConcurrentDictionary<int, DateTime> OnlineQueue = new ConcurrentDictionary<int, DateTime>();
        public static int PendingCount => CmdQueue.Count;
        private static string T(string value, int max) => LogStatement.Text(value, max);
        private static void Add(string sql, params object[] values) => CmdQueue.Add(new LogStatement(sql,values));

        public static void Stock(int Frac, int Uuid, string Name, string Type, int Amount, string In) =>
            Add("INSERT INTO `stocklog` (`time`,`frac`,`uuid`,`name`,`type`,`amount`,`in`) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                DateTime.Now,Frac,Uuid,T(Name,50),T(Type,35),Amount,In=="in" ? 1 : 0);

        public static void Admin(string Admin, string Action, string Player) =>
            Add("INSERT INTO `adminlog` (`time`,`admin`,`action`,`player`) VALUES (@p0,@p1,@p2,@p3)",
                DateTime.Now,T(Admin,50),T(Action,350),T(Player,50));

        public static void Uniques(int count, int maxplayers) =>
            Add("INSERT INTO `unique` (`time`,`count`,`maxplayers`) VALUES (@p0,@p1,@p2)",DateTime.Now,count,maxplayers);

        public static void Money(string From, string To, long Amount, string Comment) =>
            Add("INSERT INTO `moneylog` (`time`,`from`,`to`,`amount`,`comment`) VALUES (@p0,@p1,@p2,@p3,@p4)",
                DateTime.Now,T(From,50),T(To,50),Amount,T(Comment,50));

        public static void Kills(string Killer, string Weapon, string Victim, string Pos) =>
            Add("INSERT INTO `killlog` (`time`,`killer`,`weapon`,`victim`,`pos`) VALUES (@p0,@p1,@p2,@p3,@p4)",
                DateTime.Now,T(Killer,50),T(Weapon,50),T(Victim,50),T(Pos,100));

        public static void ClientTryCatch(string path, string callback, string message) =>
            CmdQueue.Add(LogStatement.ClientError(DateTime.Now,path,callback,message));

        public static void FracLog(int Frac, int Me, int He, string Me1, string He1, string Action) =>
            Add("INSERT INTO `fraclog` (`time`,`frac`,`player`,`target`,`pname`,`tname`,`action`) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                DateTime.Now,T(Manager.FractionNames[Frac],25),Me,He,T(Me1,50),T(He1,50),T(Action,350));

        public static void Items(string From, string To, int Type, int Amount, string Data) =>
            Add("INSERT INTO `itemslog` (`time`,`from`,`to`,`type`,`amount`,`data`) VALUES (@p0,@p1,@p2,@p3,@p4,@p5)",
                DateTime.Now,T(From,50),T(To,50),Type,Amount,T(Data,250));

        public static void Name(int Uuid, string Old, string New) =>
            Add("INSERT INTO `namelog` (`time`,`uuid`,`old`,`new`) VALUES (@p0,@p1,@p2,@p3)",
                DateTime.Now,Uuid,T(Old,50),T(New,50));

        public static void Ban(int Admin, int Player, string Login, DateTime Until, string Reason, bool isHard) =>
            Add("INSERT INTO `banlog` (`time`,`admin`,`player`,`login`,`until`,`reason`,`ishard`) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                DateTime.Now,Admin,Player,T(Login,50),Until,T(Reason,300),isHard);

        public static void Ticket(int player,int target,int sum,string reason,string pnick,string tnick) =>
            Add("INSERT INTO `ticketlog` (`time`,`player`,`target`,`sum`,`reason`,`pnick`,`tnick`) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                DateTime.Now,player,target,sum,T(reason,300),T(pnick,60),T(tnick,60));

        public static void Arrest(int player,int target,string reason,int stars,string pnick,string tnick) =>
            Add("INSERT INTO `arrestlog` (`time`,`player`,`target`,`reason`,`stars`,`pnick`,`tnick`) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6)",
                DateTime.Now,player,target,T(reason,300),stars,T(pnick,60),T(tnick,60));

        public static void Connected(string Name,int Uuid,string SClub,string Hwid,int Id,string ip,string login)
        {
            var now = DateTime.Now;
            now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
            if (!OnlineQueue.TryAdd(Uuid,now)) return;
            Add("INSERT INTO `idlog` (`in`,`out`,`uuid`,`id`,`name`,`sclub`,`hwid`,`ip`,`login`) VALUES (@p0,NULL,@p1,@p2,@p3,@p4,@p5,@p6,@p7)",
                now,Uuid,Id,T(Name,50),T(SClub,50),T(Hwid,256),T(ip,30),T(login,50));
        }

        public static void Disconnected(int Uuid,int Id,string Reason,string login)
        {
            if (!OnlineQueue.TryRemove(Uuid,out var conn)) return;
            Add("UPDATE `idlog` SET `out`=@p0,`reason`=@p1 WHERE `in`=@p2 AND `uuid`=@p3 AND `id`=@p4",
                DateTime.Now,T(Reason,50),conn,Uuid,Id);
            var time = (int)Math.Max(0,(DateTime.Now-conn).TotalMinutes);
            if(time>0) Utils.Analytics.HelperThread.AddEvent("session_time",Accounts.Repository.GetEmailToLogin(login),"",time);
        }

        public static void UpdateName(string Name,int Uuid,int Id)
        {
            if(!OnlineQueue.TryGetValue(Uuid,out var conn)) return;
            if(Id>=0) Add("UPDATE `idlog` SET `name`=@p0 WHERE `in`=@p1 AND `uuid`=@p2 AND `id`=@p3",T(Name,50),conn,Uuid,Id);
            else Add("UPDATE `idlog` SET `name`=@p0 WHERE `in`=@p1 AND `uuid`=@p2",T(Name,50),conn,Uuid);
        }

        public static void DisconnectAll() => Add("UPDATE `idlog` SET `out`=@p0,`reason`=@p1 WHERE `out` IS NULL",DateTime.Now,"Restart");

        public static void AddInfo(string action) => Add("INSERT INTO `addinfo` (`time`,`action`) VALUES (@p0,@p1)",DateTime.Now,T(action,500));

        public static void CharacterDelete(string name,int uuid,string account,int bank) =>
            Add("INSERT INTO `deletelog` (`time`,`uuid`,`name`,`account`,`bank`) VALUES (@p0,@p1,@p2,@p3,@p4)",
                DateTime.Now,uuid,T(name,100),T(account,50),bank);

        public static void AccountLog(string account,string hwid,string ip,string sclub,string action) =>
            Add("INSERT INTO `acclog` (`time`,`login`,`hwid`,`ip`,`sclub`,`action`) VALUES (@p0,@p1,@p2,@p3,@p4,@p5)",
                DateTime.Now,T(account,50),T(hwid,256),T(ip,256),T(sclub,50),T(action,100));

        public static void EventLogAdd(string AdmName,string EventName,ushort MembersLimit,string Started) =>
            Add("INSERT INTO `eventslog` (`AdminStarted`,`EventName`,`MembersLimit`,`Started`) VALUES (@p0,@p1,@p2,@p3)",
                T(AdmName,40),T(EventName,50),MembersLimit,Started);

        public static void EventLogUpdate(string AdmName,int MembCount,string WinName,uint Reward,string Time,int RewardLimit,ushort MemLimit,string EvName) =>
            Add("UPDATE `eventslog` SET `AdminClosed`=@p0,`Members`=@p1,`Winner`=@p2,`Reward`=@p3,`Ended`=@p4,`RewardLimit`=@p5 WHERE `Winner`='Undefined' AND `MembersLimit`=@p6 AND `EventName`=@p7",
                T(AdmName,40),Math.Min(ushort.MaxValue,Math.Max(0,MembCount)),T(WinName,40),Math.Min((uint)int.MaxValue,Reward),Time,Math.Max(0,RewardLimit),MemLimit,T(EvName,50));

        public static void CasinoRouletteLog(long total) => Add("UPDATE `casinolog` SET `roulette`=`roulette`+@p0",total);
        public static void CasinoHorsesLog(long total) => Add("UPDATE `casinolog` SET `horses`=`horses`+@p0",total);
        public static void CasinoSpinsLog(long total) => Add("UPDATE `casinolog` SET `spins`=`spins`+@p0",total);
        public static void CasinoBJLog(long total) => Add("UPDATE `casinolog` SET `bj`=`bj`+@p0",total);

        // Historical RAM diagnostic has no DB table and no active caller.
        public static void AddRam(string playerName,string name,long ram) =>
            Log.Write($"RAM diagnostic: {T(name,50)} {ram}");

        public static async Task<bool> Save()
        {
            try
            {
                return await CmdQueue.DrainAsync(async entry =>
                {
                    using var command = entry.CreateCommand();
                    return await MySQL.LogsQueryAsync(command).ConfigureAwait(false);
                }).ConfigureAwait(false);
            }
            catch(Exception e)
            {
                Log.Write($"Log persistence failed: {e.GetType().Name}",nLog.Type.Error);
                return false;
            }
        }
    }
}
