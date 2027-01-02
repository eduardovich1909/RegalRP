namespace NeptuneEvo.Players.Models
{
    public class ATMData
    {
        public int Type { get; set; } = -1;
        public readonly AtmCashEntryScope CashEntry = new AtmCashEntryScope();
        // Actual business ID, not a mutable index in the character's list.
        public int BizID { get; set; } = -1;
        public int[] BizChoices { get; set; } = System.Array.Empty<int>();
        public long BizEpoch { get; set; } = -1;
        public int BizBankId { get; set; } = -1;
        public int BizType { get; set; } = -1;
        public int BizPrice { get; set; }
        public double BizRate { get; set; }
        public int BizVip { get; set; } = -1;
        public void ClearBusinessSelection()
        {
            BizChoices=System.Array.Empty<int>();BizID=-1;BizEpoch=-1;BizBankId=-1;BizType=-1;BizPrice=0;BizRate=0;BizVip=-1;
        }
        public int Amount { get; set; } = 0;
    }

    // A cash operation is authorized only by one currently selected ATM
    // form. Reopening/selecting a new form never reuses a previous token.
    public sealed class AtmCashEntryScope
    {
        private readonly object Gate=new object();
        private object Account,Character,Session;
        private int Actor,Bank,Index=-1,Type=-1;
        private string Token;
        private long Expires;
        private bool Busy;
        public bool Open(int actor,int bank,int index,object account,object character,object session)
        {
            lock(Gate)
            {
                if(Busy||actor<=0||bank<=0||index<0||account==null||character==null||session==null)return false;
                Actor=actor;Bank=bank;Index=index;Account=account;Character=character;Session=session;
                Token=null;Type=-1;Expires=0;return true;
            }
        }
        public bool Matches(int actor,int bank,object account,object character,object session,out int index)
        {
            lock(Gate)
            {
                index=Index;
                return Index>=0&&actor==Actor&&bank==Bank&&ReferenceEquals(Account,account)&&
                    ReferenceEquals(Character,character)&&ReferenceEquals(Session,session);
            }
        }
        public string Issue(int type,long now)
        {
            lock(Gate)
            {
                if(Busy||Index<0||(type!=0&&type!=1)||now<0||now>long.MaxValue-120000)return null;
                Type=type;Token=System.Guid.NewGuid().ToString("N");Expires=now+120000;return Token;
            }
        }
        public bool Take(int type,string token,long now)
        {
            lock(Gate)
            {
                if(Busy||Index<0||Token==null||Type!=type||Token!=token||now<0||now>Expires)return false;
                Token=null;Type=-1;Expires=0;Busy=true;return true;
            }
        }
        public void ClearEntry(){lock(Gate){Token=null;Type=-1;Expires=0;}}
        public void Finish(){lock(Gate){Busy=false;}}
        public void Close(){lock(Gate){Token=null;Type=-1;Expires=0;Actor=0;Bank=0;Index=-1;Account=null;Character=null;Session=null;}}
    }
}
