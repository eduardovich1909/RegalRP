using System;
using System.Threading;

namespace NeptuneEvo.Players.Models
{
    // A single immutable market quote. The UI only returns its opaque token.
    public sealed class InventoryTentData
    {
        public readonly Guid Token=Guid.NewGuid();
        public readonly string ArrayName,Container,Data;
        public readonly int Index,Value,SqlId,ItemId,Count,Price,TentIndex;
        public readonly bool Buy;
        private readonly object Session,Character,Tent,Seller,SellerSession,SellerCharacter;
        private readonly DateTime RentTime,Expires;
        private int consumed;
        public InventoryTentData(object session,object character,object tent,object seller,object sellerSession,object sellerCharacter,int tentIndex,DateTime rentTime,
            string arrayName,int index,int value,int sqlId,int itemId,int count,string data,string container,int price,bool buy,DateTime now)
        {
            Session=session;Character=character;Tent=tent;Seller=seller;SellerSession=sellerSession;SellerCharacter=sellerCharacter;TentIndex=tentIndex;RentTime=rentTime;
            ArrayName=arrayName;Index=index;Value=value;SqlId=sqlId;ItemId=itemId;Count=count;Data=data;Container=container;Price=price;Buy=buy;Expires=now.AddMinutes(2);
        }
        public bool Accepts(Guid token,bool buy,object session,object character,DateTime now)
            =>token==Token&&buy==Buy&&ReferenceEquals(Session,session)&&ReferenceEquals(Character,character)&&now<Expires&&Interlocked.CompareExchange(ref consumed,1,0)==0;
        public bool Matches(object tent,object seller,object sellerSession,object sellerCharacter,int tentIndex,DateTime rentTime,string container,int sqlId,int itemId,int count,string data,int price)
            =>ReferenceEquals(Tent,tent)&&ReferenceEquals(Seller,seller)&&ReferenceEquals(SellerSession,sellerSession)&&ReferenceEquals(SellerCharacter,sellerCharacter)&&
                TentIndex==tentIndex&&RentTime==rentTime&&Container==container&&SqlId==sqlId&&ItemId==itemId&&Count==count&&Data==data&&Price==price;
    }
}
