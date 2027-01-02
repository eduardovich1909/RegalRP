using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    [Table("regal_rb_history")]
    internal sealed class RbHistoryRow
    {
        [Column("id"),PrimaryKey,Identity] public long Id {get;set;}
        [Column("login"),NotNull] public string Login {get;set;}
        [Column("before_rb")] public int Before {get;set;}
        [Column("after_rb")] public int After {get;set;}
        [Column("delta")] public long Delta {get;set;}
        [Column("direction")] public int Direction {get;set;}
        [Column("reason"),NotNull] public string Reason {get;set;}
        [Column("occurred_utc")] public DateTime OccurredUtc {get;set;}
    }
    internal sealed class RbHistoryEntry
    {
        public string Id {get;set;}
        public string Date {get;set;}
        public long Amount {get;set;}
        public string Reason {get;set;}
    }
    internal sealed class RbHistoryPage
    {
        public RbHistoryEntry[] Rows {get;set;}
        public string Next {get;set;}
        public int Balance {get;set;}
    }
    // Capture is from installation onward, at the exact persisted balance mutation.
    // Legacy queued snapshots may coalesce multiple logical events; NEVER claim
    // those net changes are separate purchases, gifts, or income. The trigger
    // uses generic reason in that case, and capture does not infer older history.
    internal static class RbHistoryStore
    {
        internal const int PageSize=40;
        internal const string Generic="Изменение баланса";
        internal const string Initial="Начальный баланс";
        internal const string Daily="Ежедневная награда";
        internal const string CasePurchase="Покупка кейса";
        internal const string CaseReward="Награда из кейса";
        internal const string CaseSale="Продажа награды из кейса";
        internal const string ItemPurchase="Покупка в магазине";
        internal const string Sim="Смена номера телефона";
        internal const string Package="Покупка набора";
        internal const string Subscription="Подписка (итог операции)";
        internal const string SubscriptionReward="Награда подписки";
        internal const string Vip="Покупка VIP";
        internal const string Slot="Покупка слота персонажа";
        internal const string Warn="Снятие предупреждения";
        internal const string SapperStake="Ставка в игре «Сапёр»";
        internal const string SapperPayout="Выигрыш в игре «Сапёр»";
        internal const string BattlePass="Награда боевого пропуска";
        internal const string Compensation="Компенсация";
        internal const string Clothing="Покупка одежды";
        internal const string Rename="Смена имени персонажа";
        internal const string Appearance="Редактор внешности";
        internal const string Conversion="Обмен RB";
        internal const string Referral="Реферальная награда";
        internal const string Admin="Изменение администрацией";
        internal const string Vehicle="Покупка транспорта";
        internal const string Garage="Улучшение гаража";
        internal const string Family="Улучшение семьи";
        private static readonly HashSet<string> Reasons=new HashSet<string>(StringComparer.Ordinal)
        {
            Generic,Initial,Daily,CasePurchase,CaseReward,CaseSale,ItemPurchase,Sim,Package,Subscription,SubscriptionReward,Vip,Slot,Warn,
            SapperStake,SapperPayout,BattlePass,Compensation,Clothing,Rename,Appearance,Conversion,Referral,Admin,Vehicle,Garage,Family
        };
        private static int enabled;
        internal static bool Configure(ServerBD db)
        {
            bool ready=false;
            try
            {
                // Reading an empty table also proves the game account has SELECT
                // access. Schema deployment separately validates trigger/FK/index.
                ready=db!=null&&db.Execute<int>(@"SELECT COUNT(*) FROM information_schema.TABLES
                    WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_rb_history' AND ENGINE='InnoDB'")==1;
                if(ready)db.GetTable<RbHistoryRow>().Take(1).Select(r=>r.Id).ToArray();
            }
            catch{ready=false;}
            Volatile.Write(ref enabled,ready?1:0);
            return ready;
        }
        // Caller already owns the exact accounts row lock and transaction. The
        // only mutation in write is the existing authoritative CAS statement.
        // Annotate its newly inserted trigger row BEFORE the transaction commits,
        // proving exact before/after and strictly newer id. No connection/session
        // state to leak. Missing schema/metadata never creates a made-up entry.
        internal static int Label(ServerBD db,string exact,int before,int after,string reason,Func<int> write)
        {
            if(write==null)throw new ArgumentNullException(nameof(write));
            if(Volatile.Read(ref enabled)!=1||before==after||string.IsNullOrEmpty(exact)||!Reasons.Contains(reason))return write();
            // Do not swallow database exceptions here: an InnoDB deadlock could
            // have rolled back the caller's transaction. In that case the existing
            // operation must abort, never continue outside its original transaction.
            long floor=db.GetTable<RbHistoryRow>().Where(r=>r.Login==exact).Select(r=>(long?)r.Id).Max()??0;
            int affected=write();
            if(affected!=1)return affected;
            var rows=db.GetTable<RbHistoryRow>().Where(r=>r.Login==exact&&r.Id>floor&&r.Before==before&&r.After==after&&r.Reason==Generic);
            var ids=rows.Select(r=>r.Id).Take(2).ToArray();
            if(ids.Length==1)rows.Where(r=>r.Id==ids[0]).Set(r=>r.Reason,reason).Update();
            return affected;
        }
        internal static bool TryCursor(string cursor,out long id)
        {
            id=0;
            return string.IsNullOrEmpty(cursor)||cursor.Length<=19&&cursor[0]!='0'&&cursor.All(c=>c>='0'&&c<='9')&&
                long.TryParse(cursor,NumberStyles.None,CultureInfo.InvariantCulture,out id)&&id>0;
        }
        private sealed class HistoryProjection
        {
            public long Id{get;set;} public long Delta{get;set;} public DateTime OccurredUtc{get;set;} public string Reason{get;set;}
        }
        private sealed class Owner
        {
            public string Login{get;set;}
            public int Balance{get;set;}
            public int One{get;set;} public int Two{get;set;} public int Three{get;set;}
            public string Extra{get;set;}
        }
        private static bool Owns(Owner owner,int actor)
        {
            if(owner.One==actor||owner.Two==actor||owner.Three==actor)return true;
            try
            {
                using var extra=JsonDocument.Parse(owner.Extra??"[]");
                return extra.RootElement.ValueKind==JsonValueKind.Array&&extra.RootElement.EnumerateArray().Any(v=>v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out int n)&&n==actor);
            }
            catch(JsonException){return false;}
        }
        // Login comes exclusively from authenticated session, never from wire.
        // Prove account/actor linkage in DB and reject ambiguous case variants.
        internal static RbHistoryPage ReadOwned(ServerBD db,string sessionLogin,int actor,int direction,string search,string cursor)
        {
            if(db==null||Volatile.Read(ref enabled)!=1||string.IsNullOrWhiteSpace(sessionLogin)||sessionLogin.Length>50||actor<=0||
                (direction!=1&&direction!=-1)||search==null||search.Length>64||search.Any(char.IsControl)||!TryCursor(cursor,out long before))return null;
            string login=sessionLogin.ToLowerInvariant();
            // Single consistent snapshot for identity proof and private history.
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
            var owners=db.Accounts.Where(a=>a.Login.ToLower()==login).Select(a=>new Owner{Login=a.Login,Balance=a.Redbucks,One=a.Character1,Two=a.Character2,Three=a.Character3,Extra=a.Characters}).Take(2).ToArray();
            if(owners.Length!=1||!Owns(owners[0],actor)||!db.Characters.Any(c=>c.Uuid==actor&&!c.IsDelete))return null;
            string exact=owners[0].Login;
            DateTime? beforeTime=null;
            if(before>0)
            {
                beforeTime=db.GetTable<RbHistoryRow>().Where(r=>r.Login==exact&&r.Direction==direction&&r.Id==before).Select(r=>(DateTime?)r.OccurredUtc).SingleOrDefault();
                if(!beforeTime.HasValue)return null;
            }
            // Exact literal substring search; no SQL wildcard treatment. Date is
            // displayed in Moscow time; search the same date, signless RB and reason.
            // Whitelisted reasons are the only user-facing text; unknown source
            // annotations are redacted before leaving the server.
            string sql=@"SELECT id AS Id, delta AS Delta, occurred_utc AS OccurredUtc, reason AS Reason
                FROM regal_rb_history WHERE login=@login AND direction=@direction
                  AND (@hasCursor=0 OR occurred_utc<@beforeTime OR (occurred_utc=@beforeTime AND id<@before))
                  AND (@search='' OR LOCATE(LOWER(@search),LOWER(reason))>0 OR LOCATE(@search,CAST(ABS(delta) AS CHAR))>0
                    OR LOCATE(@search,DATE_FORMAT(DATE_ADD(occurred_utc,INTERVAL 3 HOUR),'%d.%m.%Y %H:%i:%s'))>0)
                ORDER BY occurred_utc DESC,id DESC LIMIT 41";
            var data=db.Query<HistoryProjection>(sql,new DataParameter("login",exact),new DataParameter("direction",direction),
                new DataParameter("hasCursor",beforeTime.HasValue?1:0),new DataParameter("beforeTime",beforeTime??new DateTime(2000,1,1)),
                new DataParameter("before",before),new DataParameter("search",search.Trim())).ToArray();
            var displayed=data.Take(PageSize).Select(r=>new RbHistoryEntry{Id=r.Id.ToString(CultureInfo.InvariantCulture),
                Date=r.OccurredUtc.AddHours(3).ToString("dd.MM.yyyy HH:mm:ss",CultureInfo.InvariantCulture),Amount=Math.Abs(r.Delta),
                Reason=Reasons.Contains(r.Reason)?r.Reason:Generic}).ToArray();
            return new RbHistoryPage{Rows=displayed,Next=data.Length>PageSize?displayed.Last().Id:null,Balance=owners[0].Balance};
        }
    }
}
