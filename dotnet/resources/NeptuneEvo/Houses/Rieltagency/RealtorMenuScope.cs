using System;
using System.Threading;
using System.Collections.Generic;

namespace NeptuneEvo.Houses.Rieltagency
{
    // One navigation purchase per issued menu. A stale close/buy packet cannot
    // consume a newer menu or be replayed against a different character.
    internal sealed class RealtorMenuScope
    {
        private readonly object account, character, session;
        private int consumed;
        private readonly Dictionary<(int kind,int id),(int propertyClass,int marketPrice)> listings=new Dictionary<(int,int),(int,int)>();
        internal string Token { get; } = Guid.NewGuid().ToString("N");
        internal RealtorMenuScope(object account, object character, object session)
        {
            this.account=account; this.character=character; this.session=session;
        }
        // A later catalog update may append a new listing, but never silently
        // change the fee/class or price that this menu originally displayed.
        internal bool RememberListing(int kind,int id,int propertyClass,int marketPrice)
        {
            if((kind!=0&&kind!=1)||id<0||marketPrice<=0)return false;
            lock(listings)
            {
                if(Volatile.Read(ref consumed)!=0||listings.ContainsKey((kind,id)))return false;
                listings.Add((kind,id),(propertyClass,marketPrice));return true;
            }
        }
        internal bool MatchesListing(int kind,int id,int propertyClass,int marketPrice)
        {
            lock(listings)return listings.TryGetValue((kind,id),out var quote)&&quote.propertyClass==propertyClass&&quote.marketPrice==marketPrice;
        }
        internal bool IsCurrent(object a, object c, object s) =>
            a!=null && c!=null && s!=null && ReferenceEquals(account,a) &&
            ReferenceEquals(character,c) && ReferenceEquals(session,s);
        internal bool TryConsume(string token, object a, object c, object s) =>
            string.Equals(Token,token,StringComparison.Ordinal) && IsCurrent(a,c,s) &&
            Interlocked.CompareExchange(ref consumed,1,0)==0;
    }
}
