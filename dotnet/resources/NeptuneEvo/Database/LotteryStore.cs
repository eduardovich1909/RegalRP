using System;
using System.Linq;
using System.Security.Cryptography;
using global::Database;
using LinqToDB;

namespace NeptuneEvo.Database
{
    public sealed class LotteryTicketResult
    {
        public uint Ticket{get;set;}
        public int Balance{get;set;}
        public int TicketCount{get;set;}
    }
    public sealed class LotteryDrawResult
    {
        public PayoutRow Payout{get;set;}
        public int TicketCount{get;set;}
        public int WinnerTickets{get;set;}
        public bool AlreadyCompleted{get;set;}
    }
    public static class LotteryStore
    {
        public const int TicketPrice=500,JackpotPerTicket=350;
        private static bool LockRound(ServerBD db,uint expected)=>
            db.Lottery.Where(l=>l.Number==expected).Set(l=>l.Number,l=>l.Number).Update()==1&&db.Lottery.Count()==1;
        // Caller must hold a transaction. The round row serializes this
        // allocation with draws and other ticket sales. No wallet mutation here.
        internal static LotteryTicketResult ReserveTicket(ServerBD db,uint round,int uuid)
        {
            if(uuid<=0||!LockRound(db,round))return null;
            var tickets=db.LotteryPlayers.Where(t=>t.Number==round);
            int count=tickets.Count();
            if(count>=int.MaxValue/JackpotPerTicket)return null;
            var highest=tickets.Select(r=>(uint?)r.Ticket).Max()??0;
            if(highest==uint.MaxValue||tickets.Select(r=>r.Ticket).Distinct().Count()!=count||
                tickets.Any(r=>r.Ticket==0||r.Player<=0))return null;
            uint ticket=highest+1;
            if(db.Insert(new LotteryPlayers{Number=round,Ticket=ticket,Player=uuid})!=1)
                throw new InvalidOperationException("Lottery ticket insertion failed.");
            return new LotteryTicketResult{Ticket=ticket,TicketCount=count+1};
        }
        public static LotteryTicketResult Buy(ServerBD db,uint round,int uuid,int expectedCash)
        {
            if(uuid<=0||expectedCash<TicketPrice)return null;
            using var tx=db.BeginTransaction();
            var ticket=ReserveTicket(db,round,uuid);
            if(ticket==null)return null;
            int after=expectedCash-TicketPrice;
            if(db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete&&c.Money==expectedCash).Set(c=>c.Money,after).Update()!=1)return null;
            tx.Commit();ticket.Balance=after;return ticket;
        }
        public static LotteryDrawResult Draw(ServerBD db,uint expectedRound)
        {
            string key="lottery:"+expectedRound;
            using var tx=db.BeginTransaction();
            if(!LockRound(db,expectedRound))
            {
                var old=db.GetTable<PayoutRow>().SingleOrDefault(r=>r.Source==key);
                if(old==null)return null;
                var oldTickets=db.LotteryPlayers.Where(t=>t.Number==expectedRound);
                return new LotteryDrawResult{Payout=old,TicketCount=oldTickets.Count(),WinnerTickets=oldTickets.Count(t=>t.Player==old.Uuid),AlreadyCompleted=true};
            }
            if(expectedRound==uint.MaxValue)return null;
            var tickets=db.LotteryPlayers.Where(t=>t.Number==expectedRound).OrderBy(t=>t.Ticket).ToList();
            if(tickets.Count==0||tickets.Count>int.MaxValue/JackpotPerTicket||tickets.Any(t=>t.Player<=0||t.Ticket==0)||
                tickets.Select(t=>t.Ticket).Distinct().Count()!=tickets.Count)return null;
            var winner=tickets[RandomNumberGenerator.GetInt32(tickets.Count)];
            // A deleted/missing character cannot be a silent lost jackpot: retain
            // the obligation for reconciliation instead of redrawing a paid ticket.
            var payout=PayoutStore.Enqueue(db,key,winner.Player,tickets.Count*JackpotPerTicket,false,winner.Ticket.ToString());
            if(payout==null)return null;
            if(db.Lottery.Where(l=>l.Number==expectedRound).Set(l=>l.Number,expectedRound+1).Update()!=1)
                throw new InvalidOperationException("Lottery draw advancement failed.");
            tx.Commit();
            return new LotteryDrawResult{Payout=payout,TicketCount=tickets.Count,WinnerTickets=tickets.Count(t=>t.Player==winner.Player)};
        }
    }
}
