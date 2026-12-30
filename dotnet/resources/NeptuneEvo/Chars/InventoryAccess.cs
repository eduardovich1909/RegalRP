using System;
using System.Linq;
using NeptuneEvo.Handles;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Character;
using NeptuneEvo.Players;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Table.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using NeptuneEvo.Core;
using Redage.SDK;

namespace NeptuneEvo.Chars
{
    internal static class InventoryAccess
    {
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,byte> Blocked=new System.Collections.Concurrent.ConcurrentDictionary<string,byte>();
        public static bool IsBlocked(string name)=>!string.IsNullOrEmpty(name)&&Blocked.ContainsKey(name);
        public static void Block(string name){if(!string.IsNullOrEmpty(name))Blocked.TryAdd(name,0);}

        public static bool CanRead(ExtPlayer player,string location,int slot)
        {
            var s=player.GetSessionData();var c=player.GetCharacterData();
            if(s==null||c==null||Inventory.Drop.Repository.IsActorFrozen(c.UUID)||!s.IsConnect||!s.BalanceWritesOpen||s.DeathData.InDeath||s.CuffedData.Cuffed||s.CreatorData.Inside||
                !InventoryMoveRules.IsLocation(location))return false;
            if(Blocked.ContainsKey(Repository.GetLocationName(player,location)??""))return false;
            if(location=="accessories"&&slot==8)
            {
                var equipped=Repository.GetItemData(player,"accessories",8);
                if(equipped.ItemId==ItemId.Bag&&Inventory.Drop.Repository.IsBackpackFrozen(equipped.SqlId))return false;
            }
            if(location=="backpack")
            {
                var bag=Repository.GetItemData(player,"accessories",8);
                if(bag.ItemId!=ItemId.Bag||bag.SqlId<=0)return false;
            }
            if(location=="trade")
            {
                var trade=s.ItemsTrade;
                var target=trade?.Target;
                var ts=target?.GetSessionData();
                if(target==null||!target.IsCharacterData()||ts?.ItemsTrade?.Target!=player||ts.ItemsTrade.Id!=trade.Id||trade.OwnerUuid!=c.UUID||trade.OtherUuid!=target.GetUUID()||!ts.IsConnect||
                   trade.Status!=0||ts.ItemsTrade.Status!=0||UpdateData.GetPlayerDimension(player)!=UpdateData.GetPlayerDimension(target)||
                   player.Position.DistanceTo(target.Position)>5)return false;
            }
            if(location!="other")return InventoryMoveRules.Slot(slot,Repository.GetMaxSlots(player,location));
            string name=s.InventoryOtherLocationName;
            if(string.IsNullOrEmpty(name)||!InventoryMoveRules.Slot(slot,s.InventoryOtherMaxSlots)||
                !Repository.InventoryOtherPlayers.TryGetValue(name,out var viewers)||!viewers.Contains(player)||
                s.InventoryOtherAnchor==null||UpdateData.GetPlayerDimension(player)!=s.InventoryOtherDimension||
                player.Position.DistanceTo(s.InventoryOtherAnchor)>5)return false;
            string[] parts=name.Split('_');
            if(parts.Length<2)return false;
            int.TryParse(parts[1],out int id);
            switch(parts[0])
            {
                case "warehouse":return id==c.UUID;
                case "Fraction":return id>0&&id==player.GetFractionId()&&s.OnFracStock==id&&player.IsFractionAccess(RankToAccess.OpenWeaponStock);
                case "Organization":
                    var org=player.GetOrganizationData();
                    return org!=null&&org.Id==id&&org.Status&&org.IsOpenStock&&c.InsideOrganizationID==id;
                case "furniture":return id>0&&c.InsideHouseID==id;
                case "weapon":return id>0&&Repository.isItem(player,"inventory",id)!=null;
                case "CarKey":return id>0&&Repository.isItem(player,"inventory",id)?.Item.ItemId==ItemId.KeyRing;
                case "vehicle":
                    var v=s.SelectData.SelectedVeh as ExtVehicle;
                    if(v==null||!v.Exists||v.GetVehicleLocalData()?.BagInUse!=true||
                        UpdateData.GetPlayerDimension(player)!=UpdateData.GetVehicleDimension(v)||player.Position.DistanceTo(v.Position)>5||
                        (c.AdminLVL==0&&VehicleStreaming.GetDoorState(v,DoorId.DoorTrunk)==DoorState.DoorClosed))return false;
                    var data=VehicleManager.GetVehicleToNumber(v.NumberPlate);
                    return name=="vehicle_"+(data!=null?data.SqlId.ToString():v.NumberPlate);
                case "tent":
                    int tentIndex=Inventory.Tent.Repository.GetUUIDToIndex(id);
                    return id>0&&Inventory.Tent.Repository.TentsData.TryGetValue(tentIndex,out var tent)&&tent.player?.GetCharacterData()?.UUID==id;
                case "airdrop":case "matwar":case "helicrash":return id>=0;
                default:return false;
            }
        }
        public static bool CanDrop(ExtPlayer player,string location,int slot)=>
            CanRead(player,location,slot)&&location!="trade"&&location!="fastSlots"&&location!="other";
        public static bool CanStack(ExtPlayer player,string from,int index,int action,int count,bool isBuy=false)
        {
            if(action<0||action>2||count<=0||from=="accessories"||from=="fastSlots"||!CanRead(player,from,index))return false;
            var s=player.GetSessionData();var c=player.GetCharacterData();
            var item=Repository.GetItemData(player,from,index);
            if(item.ItemId==ItemId.Debug||item.SqlId<=0||count>item.Count||!Repository.ItemsInfo.TryGetValue(item.ItemId,out var info)||
                count>Math.Max(1,info.Stack))return false;
            bool fromTent=from=="other"&&s.InventoryOtherType==11;
            bool myTent=s.InventoryOtherLocationName=="tent_"+c.UUID;
            if(fromTent&&!myTent&&!isBuy)return false;
            if(action==0)return item.Price==0&&info.Stack>1&&count<item.Count;
            if(action==1)return CanDrop(player,from,index)&&item.Price==0;
            if(from=="other"||from=="backpack"||from=="trade")
                return fromTent?(myTent||isBuy):item.Price==0;
            if(item.Price!=0)return false;
            if(s.InventoryOtherLocationName!=null)
            {
                if(!CanRead(player,"other",0))return false;
                if(s.InventoryOtherType==11)return myTent&&item.ItemId!=ItemId.CarKey;
                return CanPlace(player,"other",0,item,from);
            }
            if(s.ItemsTrade!=null)return CanRead(player,"trade",0);
            return CanRead(player,"backpack",0)&&CanPlace(player,"backpack",0,item,from);
        }
        public static bool CanMove(ExtPlayer player,string from,int source,string to,int destination)
        {
            bool maskToggle=(from=="fastSlots"&&source==4&&to=="accessories"&&destination==1)||(from=="accessories"&&source==1&&to=="fastSlots"&&destination==4);
            if((!InventoryMoveRules.EquipRoute(from,to)&&!maskToggle)||!CanRead(player,from,source)||!CanRead(player,to,destination)||
               (from==to&&source==destination))return false;
            var s=player.GetSessionData();
            // The market sells through its own purchase/confirmation flow only.
            if((from=="other"||to=="other")&&s.InventoryOtherType==11)return false;
            var a=Repository.GetItemData(player,from,source);var b=Repository.GetItemData(player,to,destination);
            if(maskToggle&&(a.ItemId!=ItemId.Mask||(b.ItemId!=ItemId.Debug&&b.ItemId!=ItemId.Mask)))return false;
            if(a.ItemId==ItemId.Debug||a.SqlId<=0||a.Price!=0||b.Price!=0||
                (player.IsInVehicle&&(a.ItemId==ItemId.BodyArmor||b.ItemId==ItemId.BodyArmor))||
                (b.ItemId!=ItemId.Debug&&(b.SqlId<=0||b.SqlId==a.SqlId)))return false;
            return CanPlace(player,to,destination,a,from)&&CanPlace(player,from,source,b,to);
        }
        internal static bool CanEquipClothing(ExtPlayer player,InventoryItemData item)
        {
            var character=player.GetCharacterData();if(character==null||item==null)return false;
            if(item.ItemId==ItemId.BodyArmor)return !player.IsInVehicle;
            if(!item.TryGetVariant(out int variation,out int texture))return false;
            // Backpacks use a shared model list and must remain usable with their own contents.
            if(item.ItemId==ItemId.Bag)return true;
            if(item.ItemId==ItemId.Mask)
                return ClothesComponents.ClothesComponentData.TryGetValue(character.Gender,out var sets)&&sets.TryGetValue(ClothesComponent.Masks,out var masks)&&
                    masks.TryGetValue(variation,out var mask)&&(mask.Textures==null||mask.Textures.Count==0||mask.Textures.Contains(texture));
            return item.TryGetGender(out bool gender)&&gender==character.Gender;
        }
        internal static bool CanPlace(ExtPlayer player,string location,int slot,InventoryItemData item,string from)
        {
            var s=player.GetSessionData();
            if(location=="accessories"&&slot==8)
            {
                var equipped=Repository.GetItemData(player,"accessories",8);
                if(equipped.ItemId==ItemId.BagWithMoney||equipped.ItemId==ItemId.BagWithDrill)return false;
            }
            if(item.ItemId==ItemId.Debug)return true;
            if(!Repository.ItemsInfo.TryGetValue(item.ItemId,out var info)||item.Count<=0||item.Count>Math.Max(1,info.Stack))return false;
            if(location=="accessories")
            {
                if(!Repository.AccessoriesInfo.TryGetValue(slot,out var expected)||item.ItemId!=expected)return false;
                return CanEquipClothing(player,item);
            }
            if(location=="fastSlots")
            {
                // Slot 4 is a legacy migration-out-only location. Slot 5 is reserved for the independent mask toggle.
                if(slot==Repository.QuickSlotCount)return false;
                if(slot==4)return item.ItemId==ItemId.Mask&&CanEquipClothing(player,item);
                int id=(int)item.ItemId;
                return info.functionType==newItemType.Weapons||info.functionType==newItemType.MeleeWeapons||
                    new[]{1,3,5,6,7,8,9,10,225,226,227,228,229,230,231,232,233,280,388,389}.Contains(id)||item.ItemId==ItemId.VehicleNumber;
            }
            if(location=="backpack"&&(item.ItemId==ItemId.Bag||item.ItemId==ItemId.BagWithMoney))return false;
            if(location!="other")return true;
            if(from=="other")return true; // rearranging the already-authorized container
            if(item.ItemId==ItemId.BagWithMoney)return false;
            switch(s.InventoryOtherType)
            {
                case 2:return info.functionType==newItemType.Weapons||info.functionType==newItemType.MeleeWeapons;
                case 3:return info.functionType!=newItemType.Clothes&&info.functionType!=newItemType.Weapons&&
                    !new[]{109,12,15,19,40,41}.Contains((int)item.ItemId);
                case 4:return info.functionType==newItemType.Clothes;
                case 5:case 6:return info.functionType==newItemType.Weapons||info.functionType==newItemType.Ammo||item.ItemId==ItemId.BodyArmor;
                case 7:return item.ItemId==ItemId.CarKey;
                case 9:
                    // Validate the component against the actual owned game item and allowed native catalog.
                    int parentId=int.Parse(s.InventoryOtherLocationName.Split('_')[1]);
                    var parent=Repository.isItem(player,"inventory",parentId);
                    if(parent==null||info.functionType!=newItemType.Modification)return false;
                    uint hash=(uint)WeaponRepository.GetHash(parent.Item.ItemId.ToString());
                    var component=(item.Data??"").Split('_');
                    return component.Length>=2&&uint.TryParse(component[1],out uint componentHash)&&
                        WeaponComponents.WeaponsComponents.TryGetValue(hash,out var supported)&&supported.Components.ContainsKey(componentHash);
                case 10:case 12:return false;
                case 1:return !s.InventoryOtherArmy||!new[]{237,238,239,240,241,242}.Contains((int)item.ItemId);
                default:return false;
            }
        }
    }
}
