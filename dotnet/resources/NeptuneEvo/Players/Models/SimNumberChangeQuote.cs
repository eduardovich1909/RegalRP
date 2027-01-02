using System;
namespace NeptuneEvo.Players.Models
{
    internal sealed class SimNumberChangeQuote
    {
        internal readonly object Account,Character,Session;
        internal readonly int Actor,OldNumber,Number,Price,Request;
        internal readonly string Token=Guid.NewGuid().ToString("N");
        internal readonly DateTime Expires=DateTime.UtcNow.AddSeconds(30);
        internal SimNumberChangeQuote(int actor,int oldNumber,int number,int price,int request,object account,object character,object session)
        {Account=account;Character=character;Session=session;Actor=actor;OldNumber=oldNumber;Number=number;Price=price;Request=request;}
    }
}
