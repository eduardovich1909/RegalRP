using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using NeptuneEvo.MoneySystem;

namespace NeptuneEvo.Database
{
    public sealed class StoredAuctionBet
    {
        public int UUID{get;set;}
        public string Name{get;set;}
        public int Bet{get;set;}
    }
    public sealed class AuctionBidResult
    {
        public Auctions Auction{get;set;}
        public int Balance{get;set;}
        public int Charge{get;set;}
    }
    public sealed class AuctionSettlementResult
    {
        public bool Sold{get;set;}
        public int Recipient{get;set;}
        public string Owner{get;set;}
        public int PropertyBank{get;set;}
        public int PropertyBalance{get;set;}
        public string RecipientBusinesses{get;set;}
        public string SellerBusinesses{get;set;}
    }
    public static class AuctionStore
    {
        private const string Government="Государство";
        private static string Name(global::Database.Characters c)=>
            c==null||string.IsNullOrWhiteSpace(c.Firstname)||string.IsNullOrWhiteSpace(c.Lastname)?null:c.Firstname+"_"+c.Lastname;
        private static string HouseId(int id)=>id.ToString(CultureInfo.InvariantCulture);
        private static bool ValidArray(string input)
        {
            if(input==null||input.Length>65000)return false;
            try{using var doc=JsonDocument.Parse(input);return doc.RootElement.ValueKind==JsonValueKind.Array;}
            catch(JsonException){return false;}
        }
        private static string SyncBusinesses(ServerBD db,int uuid,string owner)
        {
            string list=JsonSerializer.Serialize(db.Businesses.Where(b=>b.Owner==owner).Select(b=>b.Id).OrderBy(id=>id).ToList());
            if(list.Length>50||db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Biz,list).Update()!=1)
                throw new InvalidOperationException("Business ownership list update failed.");
            return list;
        }
        private static bool OwnsAny(ServerBD db,int type,string owner)=>
            type==0?db.Houses.Any(h=>h.Owner==owner):type==1&&db.Businesses.Any(b=>b.Owner==owner);

        // Escrow ownership and the new auction row are committed in the same transaction.
        public static Auctions Create(ServerBD db,int type,int element,int seller,string title,string text,string image,int price,DateTime end)
        {
            if(type<0||type>2||element<0||seller<=0||price<=0||price==int.MaxValue||!BalanceRules.TryAuctionCharge(price+1,out _)||
               string.IsNullOrWhiteSpace(title)||title.Length>64||(text?.Length??0)>264||(image?.Length??0)>154)return null;
            using var tx=db.BeginTransaction();
            var sellerQuery=db.Characters.Where(c=>c.Uuid==seller&&!c.IsDelete);
            if(sellerQuery.Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
            string owner=Name(sellerQuery.Single());
            if(owner==null)return null;
            string holder="";
            if(type==0)
            {
                var asset=db.Houses.Where(h=>h.Id==HouseId(element)&&h.Owner==owner);
                if(asset.Set(h=>h.Owner,h=>h.Owner).Update()!=1||db.Auctions.Any(a=>a.Type==type&&a.ElementId==element&&!a.IsEnd))return null;
                if(asset.Set(h=>h.Owner,"").Set(h=>h.Roommates,"{}").Update()!=1)return null;
            }
            else if(type==1)
            {
                var asset=db.Businesses.Where(b=>b.Id==element&&b.Owner==owner);
                if(asset.Set(b=>b.Owner,b=>b.Owner).Update()!=1||db.Auctions.Any(a=>a.Type==type&&a.ElementId==element&&!a.IsEnd))return null;
                holder=Government;
                if(asset.Set(b=>b.Owner,Government).Update()!=1)return null;
                SyncBusinesses(db,seller,owner);
            }
            else
            {
                var asset=db.Vehicles.Where(v=>v.AutoId==element&&v.Holder==owner);
                if(asset.Set(v=>v.Holder,v=>v.Holder).Update()!=1||db.Auctions.Any(a=>a.Type==type&&a.ElementId==element&&!a.IsEnd))return null;
                holder=owner+"_Auction";
                if(asset.Set(v=>v.Holder,holder).Update()!=1)return null;
            }
            var listing=new Auctions{Type=type,ElementId=element,CreateUUID=seller,Title=title,Text=text??"",Image=image??"",
                Time=end,CreatePrice=price,LastPrice=price,BetsData="[]",EscrowHolder=holder,IsEnd=false};
            listing.AutoId=db.InsertWithInt32Identity(listing);
            if(listing.AutoId<=0)throw new InvalidOperationException("Auction escrow insert failed.");
            tx.Commit();return listing;
        }

        public static AuctionBidResult PlaceBid(ServerBD db,int id,int priorBidder,int priorPrice,int buyer,int bankId,int expectedBalance,int price,DateTime now)
        {
            if(id<=0||buyer<=0||bankId<=0||priorBidder<0||priorPrice<=0||priorBidder==buyer||price<=priorPrice||
                !BalanceRules.TryAuctionCharge(price,out int charge)||charge>expectedBalance)return null;
            using var tx=db.BeginTransaction();
            var lotQuery=db.Auctions.Where(a=>a.AutoId==id&&!a.IsEnd&&a.Time>now&&a.LastBetUUID==priorBidder&&a.LastPrice==priorPrice);
            if(lotQuery.Set(a=>a.LastPrice,a=>a.LastPrice).Update()!=1)return null;
            var lot=lotQuery.Single();
            if(lot.CreateUUID==buyer||lot.Type<0||lot.Type>2)return null;
            bool escrowed;
            if(lot.Type==0)escrowed=db.Houses.Where(h=>h.Id==HouseId(lot.ElementId)&&h.Owner=="").Set(h=>h.Owner,h=>h.Owner).Update()==1;
            else if(lot.Type==1)escrowed=db.Businesses.Where(b=>b.Id==lot.ElementId&&b.Owner==Government).Set(b=>b.Owner,b=>b.Owner).Update()==1;
            else
            {
                string holder=lot.EscrowHolder;
                if(string.IsNullOrEmpty(holder))
                {
                    var seller=db.Characters.SingleOrDefault(c=>c.Uuid==lot.CreateUUID);
                    holder=Name(seller)==null?null:Name(seller)+"_Auction";
                }
                escrowed=holder!=null&&db.Vehicles.Where(v=>v.AutoId==lot.ElementId&&v.Holder==holder).Set(v=>v.Holder,v=>v.Holder).Update()==1;
            }
            if(!escrowed)return null;

            var buyerRow=db.Characters.SingleOrDefault(c=>c.Uuid==buyer&&!c.IsDelete&&c.Bank==bankId);
            string owner=Name(buyerRow);
            if(owner==null)return null;
            var bank=db.Money.Where(m=>m.Id==bankId&&m.Type==1&&m.Holder==owner&&m.Balance==expectedBalance);
            if(bank.Set(m=>m.Balance,m=>m.Balance).Update()!=1)return null;
            if(OwnsAny(db,lot.Type,owner)||(lot.Type<2&&db.Auctions.Any(a=>a.Type==lot.Type&&a.AutoId!=id&&!a.IsEnd&&a.LastBetUUID==buyer)))return null;
            List<StoredAuctionBet> bets;
            try{bets=JsonSerializer.Deserialize<List<StoredAuctionBet>>(lot.BetsData)??new List<StoredAuctionBet>();}
            catch(JsonException){return null;}
            if(bets.Any(b=>b==null||b.UUID<=0||b.Bet<=0))return null;
            if(priorBidder>0&&priorPrice>0&&PayoutStore.Enqueue(db,$"auction-refund:{id}:{priorPrice}",priorBidder,priorPrice,true)==null)return null;
            bets.Add(new StoredAuctionBet{UUID=buyer,Name=owner,Bet=price});
            string history=JsonSerializer.Serialize(bets);
            if(history.Length>30000)return null;
            int count=bets.Select(b=>b.UUID).Distinct().Count();
            int balance=expectedBalance-charge;
            if(bank.Set(m=>m.Balance,balance).Update()!=1||
                lotQuery.Set(a=>a.LastBetUUID,buyer).Set(a=>a.LastPrice,price).Set(a=>a.BetCount,count).Set(a=>a.BetsData,history).Update()!=1)
                throw new InvalidOperationException("Auction bid commit failed.");
            tx.Commit();
            lot.LastBetUUID=buyer;lot.LastPrice=price;lot.BetCount=count;lot.BetsData=history;
            return new AuctionBidResult{Auction=lot,Balance=balance,Charge=charge};
        }

        // Property transfer, optional tax reserve, recipient list, payout obligation
        // and terminal auction state share one commit. No asset, no seller payout.
        public static AuctionSettlementResult Settle(ServerBD db,int id,int priorBidder,int priorPrice,DateTime now,bool force,
            int propertyBank,int propertyBalance,string products,string orders)
        {
            if(id<=0||propertyBalance<0||priorBidder<0||(priorBidder>0&&priorPrice<=0))return null;
            using var tx=db.BeginTransaction();
            var query=db.Auctions.Where(a=>a.AutoId==id&&!a.IsEnd&&a.LastBetUUID==priorBidder&&a.LastPrice==priorPrice&&(force||a.Time<=now));
            if(query.Set(a=>a.IsEnd,a=>a.IsEnd).Update()!=1)return null;
            var lot=query.Single();
            if(lot.Type<0||lot.Type>2||lot.CreateUUID<=0)return null;
            var seller=db.Characters.SingleOrDefault(c=>c.Uuid==lot.CreateUUID);
            var targetQuery=db.Characters.Where(c=>c.Uuid==priorBidder&&!c.IsDelete);
            bool sold=priorBidder>0&&priorBidder!=lot.CreateUUID&&priorPrice>0&&targetQuery.Set(c=>c.Money,c=>c.Money).Update()==1;
            var winner=sold?targetQuery.Single():null;
            string winnerName=Name(winner);
            if(sold&&(winnerName==null||OwnsAny(db,lot.Type,winnerName)))sold=false;
            if(!sold&&(seller==null||seller.IsDelete))return null;
            int uuid=sold?priorBidder:lot.CreateUUID;
            string owner=sold?winnerName:Name(seller);
            if(owner==null)return null;
            if(!sold&&db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete).Set(c=>c.Money,c=>c.Money).Update()!=1)return null;
            if(lot.Type==0)
            {
                if(propertyBank<=0||db.Houses.Where(h=>h.Id==HouseId(lot.ElementId)&&h.Owner==""&&h.Bank==propertyBank)
                    .Set(h=>h.Owner,owner).Set(h=>h.Roommates,"{}").Update()!=1)return null;
            }
            else if(lot.Type==1)
            {
                if(propertyBank<=0||!ValidArray(products)||!ValidArray(orders)||
                    db.Businesses.Where(b=>b.Id==lot.ElementId&&b.Owner==Government&&b.Money==propertyBank)
                    .Set(b=>b.Owner,owner).Set(b=>b.Products,products).Set(b=>b.Orders,orders).Update()!=1)return null;
            }
            else
            {
                string holder=string.IsNullOrEmpty(lot.EscrowHolder)?(Name(seller)==null?null:Name(seller)+"_Auction"):lot.EscrowHolder;
                if(holder==null||db.Vehicles.Where(v=>v.AutoId==lot.ElementId&&v.Holder==holder).Set(v=>v.Holder,owner).Update()!=1)return null;
            }
            if(lot.Type<2 && db.Money.Where(m=>m.Id==propertyBank&&m.Type==lot.Type+2).Set(m=>m.Balance,propertyBalance).Update()!=1)return null;
            string recipientBusinesses=null,sellerBusinesses=null;
            if(lot.Type==1)
            {
                recipientBusinesses=SyncBusinesses(db,uuid,owner);
                if(sold&&seller!=null&&Name(seller)!=null)sellerBusinesses=SyncBusinesses(db,lot.CreateUUID,Name(seller));
            }
            if(sold)
            {
                if(PayoutStore.Enqueue(db,$"auction-sale:{id}",lot.CreateUUID,priorPrice,true)==null)return null;
            }
            else if(priorBidder>0&&priorPrice>0)
            {
                if(PayoutStore.Enqueue(db,$"auction-cancel:{id}",priorBidder,priorPrice,true)==null)return null;
            }
            if(query.Set(a=>a.IsEnd,true).Update()!=1)throw new InvalidOperationException("Auction settlement receipt failed.");
            tx.Commit();
            return new AuctionSettlementResult{Sold=sold,Recipient=uuid,Owner=owner,PropertyBank=propertyBank,
                PropertyBalance=propertyBalance,RecipientBusinesses=recipientBusinesses,SellerBusinesses=sellerBusinesses};
        }
    }
}
