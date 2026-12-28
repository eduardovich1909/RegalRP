using System;
using System.Linq;
using System.Security.Cryptography;

namespace NeptuneEvo.MoneySystem
{
    // All values are the server's fictional in-game currency, never money payments.
    public static class SapperRules
    {
        public const int Rows=7, Columns=5;
        private static readonly int[] Tenths={10,11,12,14,16,20,25,30};
        public static bool ValidStake(int amount)=>amount>=10 && amount<=5000;
        public static int Payout(int stake,int progress)
        {
            if(!ValidStake(stake)||progress<0||progress>Rows) throw new ArgumentOutOfRangeException();
            return (stake*Tenths[progress]+5)/10;
        }
        public static string NewBoard()=>new string(Enumerable.Range(0,Rows)
            .Select(_=>(char)('0'+RandomNumberGenerator.GetInt32(Columns))).ToArray());
        public static bool ValidBoard(string mines)=>mines!=null && mines.Length==Rows && mines.All(c=>c>='0'&&c<'0'+Columns);
        public static bool TryPick(string mines,int progress,int row,int column,out int mine,out bool lost)
        {
            mine=-1;lost=false;
            if(!ValidBoard(mines)||progress<0||progress>=Rows||row!=progress||column<0||column>=Columns)return false;
            mine=mines[row]-'0';lost=column==mine;return true;
        }
    }
}
