using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Character;
using NeptuneEvo.Players;

namespace NeptuneEvo.Players.Phone.Property.Businesses
{
    public class Events : Script
    {
        [RemoteEvent("server.phone.business.load")]
        public void GetData(ExtPlayer player, int bizId) {if(Legacy(player))Repository.GetData(player,bizId,0);}
        private static bool Legacy(ExtPlayer p)=>p.GetSessionData()?.SelectData.TabletPropertyRequest==0;
        private static bool Current(ExtPlayer player,int bizId,int request)
        {
            var s=player.GetSessionData();var c=player.GetCharacterData();
            return s!=null&&c!=null&&s.IsConnect&&c.IsSpawned&&s.Name==player.Name&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)&&request>0&&s.SelectData.TabletPropertyRequest==request&&s.SelectData.SelectedBiz==bizId&&c.BizIDs.Contains(bizId)&&NeptuneEvo.Core.BusinessManager.BizList.TryGetValue(bizId,out var biz)&&biz!=null&&!biz.IsDeleted&&biz.Owner==player.Name;
        }
        [RemoteEvent("server.tablet.business.load")]
        public void LoadTablet(ExtPlayer player,int bizId,int request){if(request>0)Repository.GetData(player,bizId,request);}
        [RemoteEvent("server.tablet.business.close")]
        public void CloseTablet(ExtPlayer p,int id,int request)
        {var s=p.GetSessionData();if(s!=null&&request>0&&s.SelectData.SelectedBiz==id&&s.SelectData.TabletPropertyRequest==request){s.SelectData.TabletPropertyRequest=0;s.SelectData.SelectedBiz=-1;s.SelectData.TabletBulkOrderToken=System.Guid.Empty;}}
        [RemoteEvent("server.tablet.business.extraCharge")]
        public void TabletExtraCharge(ExtPlayer p,int id,int req,string name,int value){if(Current(p,id,req))Repository.ExtraCharge(p,name,value);}
        [RemoteEvent("server.tablet.business.addOrder")]
        public void TabletAddOrder(ExtPlayer p,int id,int req,string name,int value){if(Current(p,id,req))Repository.AddOrder(p,name,value);}
        [RemoteEvent("server.tablet.business.cancelOrder")]
        public void TabletCancelOrder(ExtPlayer p,int id,int req,int uid){if(Current(p,id,req))Repository.CancelOrder(p,uid);}
        [RemoteEvent("server.tablet.business.maxProducts")]
        public void TabletMaxProducts(ExtPlayer p,int id,int req){if(Current(p,id,req)&&NeptuneEvo.Core.BusinessManager.BizList.TryGetValue(id,out var biz))lock(biz){if(Current(p,id,req)&&!biz.IsAuction)Repository.MaxProducts(p);}}
        [RemoteEvent("server.tablet.business.sell")]
        public void TabletSell(ExtPlayer p,int id,int req){if(Current(p,id,req))Repository.OnSell(p);}
        [RemoteEvent("server.tablet.business.loadStats")]
        public void TabletStats(ExtPlayer p,int id,int req){if(Current(p,id,req)){var actor=p.GetCharacterData().UUID;Trigger.SetTask(()=>NeptuneEvo.Businesses.History.Repository.GetHistory(p,id,actor,req));}}

        
        [RemoteEvent("server.phone.business.extraCharge")]
        public void ExtraCharge(ExtPlayer player, string name, int value) {if(Legacy(player))Repository.ExtraCharge(player,name,value); }
        
        [RemoteEvent("server.phone.business.addOrder")]
        public void AddOrder(ExtPlayer player, string name, int value) {if(Legacy(player))Repository.AddOrder(player,name,value); }
        
        [RemoteEvent("server.phone.business.cancelOrder")]
        public void CancelOrder(ExtPlayer player, int uid) {if(Legacy(player))Repository.CancelOrder(player,uid); }
        
        [RemoteEvent("server.phone.business.maxProducts")]
        public void MaxProducts(ExtPlayer player) {if(Legacy(player))Repository.MaxProducts(player); }
        
        [RemoteEvent("server.phone.business.sell")]
        public void OnSell(ExtPlayer player) {if(Legacy(player))Repository.OnSell(player); }
        
        
        
    }
}