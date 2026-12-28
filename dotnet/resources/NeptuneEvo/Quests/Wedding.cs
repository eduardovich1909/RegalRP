using Database;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using LinqToDB;
using NeptuneEvo.Character;
using NeptuneEvo.Accounts;
using NeptuneEvo.Chars;
using NeptuneEvo.Core;
using NeptuneEvo.Database;
using NeptuneEvo.Functions;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Quests.Models;
using Redage.SDK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Localization;

namespace NeptuneEvo.Quests
{
    class Wedding : Script
    {
        private static readonly nLog Log = new nLog("Quests.Wedding");
        public static readonly int WeddingPrice=WeddingStore.WeddingFee;
        public static readonly int DivorcioPrice=WeddingStore.NearbyDivorceFee;
        public static readonly int DivorcioOnePrice=WeddingStore.SoloDivorceFee;
        private static readonly object IntentGate=new object();
        private static readonly Vector3 PriestPosition=new Vector3(-786.86,-708.91,30.322592);
        [ServerEvent(Event.ResourceStart)]
        public void onResourceStart()
        {
            Main.CreateBlip(new Main.BlipData(622, "Церковь", new Vector3(-759.22766, -709.2103, 30.061632), 59, true));
            PedSystem.Repository.CreateQuest("cs_priest", new Vector3(-786.86f, -708.91, 30.322592), -94f, title: "~y~NPC~w~ Отец Михаил\nСвященник", colShapeEnums: ColShapeEnums.QuestWedding);
        }
        [Interaction(ColShapeEnums.QuestWedding)]
        public static void Open(ExtPlayer player, int index)
        {
            if (!FunctionsAccess.IsWorking("wedding"))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.FunctionOffByAdmins), 3000);
                return;
            }
            var sessionData = player.GetSessionData();
            if (sessionData == null) return;
            var characterData = player.GetCharacterData();
            if (characterData == null) return;
            if (sessionData.CuffedData.Cuffed)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.IsCuffed), 3000);
                return;
            }
            else if (sessionData.DeathData.InDeath)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.IsDying), 3000);
                return;
            }
            else if (Main.IHaveDemorgan(player, true)) return;

            player.SelectQuest(new PlayerQuestModel("npc_wedding", 0, 0, false, DateTime.Now));
            BattlePass.Repository.UpdateReward(player, 148);
            Trigger.ClientEvent(player, "client.quest.open", index, "npc_wedding", 0, 0, 0);
        }
        
        [Interaction(ColShapeEnums.QuestBonus)]
        public static void OpenBonus(ExtPlayer player, int index)
        {
            var sessionData = player.GetSessionData();
            if (sessionData == null) return;
            var characterData = player.GetCharacterData();
            if (characterData == null) return;
            if (sessionData.CuffedData.Cuffed)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.IsCuffed), 3000);
                return;
            }
            else if (sessionData.DeathData.InDeath)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.IsDying), 3000);
                return;
            }
            else if (Main.IHaveDemorgan(player, true)) return;

            player.SelectQuest(new PlayerQuestModel("npc_birthday", 0, 0, false, DateTime.Now));
            BattlePass.Repository.UpdateReward(player, 148);
            Trigger.ClientEvent(player, "client.quest.open", index, "npc_birthday", 0, 0, 0);
        }
        
        private static bool CanUsePriest(ExtPlayer player)
        {
            var session=player?.GetSessionData();var character=player?.GetCharacterData();
            return session!=null&&character!=null&&player.GetAccountData()!=null&&session.IsConnect&&session.BalanceWritesOpen&&
                !character.WeddingStateUncertain&&character.DemorganTime<=0&&!session.CuffedData.Cuffed&&!session.DeathData.InDeath&&
                session.CreatorData?.Inside!=true&&session.ItemsTrade==null&&!Admin.IsServerStoping&&FunctionsAccess.IsWorking("wedding")&&
                player.Dimension==0&&player.Position.DistanceTo(PriestPosition)<=5f;
        }
        private static bool Near(ExtPlayer first,ExtPlayer second)=>
            first!=null&&second!=null&&first!=second&&second.GetCharacterData()!=null&&first.Dimension==second.Dimension&&
            first.Position.DistanceTo(second.Position)<=5f;
        private static bool Exact(ExtPlayer player,int uuid,string name)
        {
            var c=player?.GetCharacterData();var s=player?.GetSessionData();
            return c!=null&&s!=null&&s.IsConnect&&c.UUID==uuid&&s.Name==name&&c.FirstName+"_"+c.LastName==name;
        }
        private static void ClearIntent(WeddingData intent)
        {
            if(intent==null)return;
            var a=intent.Payer?.GetSessionData();var b=intent.Partner?.GetSessionData();
            if(a?.WeddingData==intent)a.WeddingData=null;
            if(b?.WeddingData==intent)b.WeddingData=null;
        }
        private static WeddingData ActiveIntent(SessionData session)
        {
            var intent=session?.WeddingData;
            if(intent!=null&&intent.Expires<=DateTime.UtcNow){ClearIntent(intent);return null;}
            return intent;
        }
        public static void Perform(ExtPlayer player)
        {
            if(!CanUsePriest(player))return;
            var character=player.GetCharacterData();
            int type=character.WeddingUUID==0?0:1;
            int price=type==0?WeddingPrice:Near(player,Main.GetPlayerByUUID(character.WeddingUUID))?DivorcioPrice:DivorcioOnePrice;
            Trigger.ClientEvent(player,"client.wedding.open",type,price);
        }
        [RemoteEvent("server.wedding.married")]
        public void OpenDialog(ExtPlayer player,string name,int typeSurname)
        {
            try
            {
                if(!CanUsePriest(player))return;
                var session=player.GetSessionData();var character=player.GetCharacterData();
                ExtPlayer target=null;int type,price,partnerUuid;string partnerName;
                if(character.WeddingUUID==0)
                {
                    if(typeSurname<0||typeSurname>2||string.IsNullOrWhiteSpace(name)||name.Length>50)return;
                    target=int.TryParse(name,out int id)?Main.GetPlayerByID(id):(ExtPlayer)NAPI.Player.GetPlayerFromName(name);
                    if(target==player||!Near(player,target)||!CanUsePriest(target)||target.GetCharacterData().WeddingUUID!=0)
                    {
                        Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Для брака нужен свободный игрок рядом со священником.",4000);return;
                    }
                    partnerUuid=target.GetCharacterData().UUID;partnerName=target.GetSessionData().Name;
                    type=0;price=WeddingPrice;
                }
                else
                {
                    partnerUuid=character.WeddingUUID;
                    if(partnerUuid==character.UUID||!Main.PlayerNames.TryGetValue(partnerUuid,out partnerName))return;
                    target=Main.GetPlayerByUUID(partnerUuid);
                    type=Near(player,target)?1:2;price=type==1?DivorcioPrice:DivorcioOnePrice;typeSurname=2;
                }
                if(UpdateData.CanIChange(player,price,true)!=255)return;
                WeddingData intent;
                lock(IntentGate)
                {
                    if(ActiveIntent(session)!=null||(type==0&&ActiveIntent(target.GetSessionData())!=null))
                    {
                        Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Дождитесь завершения предыдущего предложения.",3000);return;
                    }
                    intent=new WeddingData{Payer=player,Partner=target,PayerUuid=character.UUID,PartnerUuid=partnerUuid,
                        PayerName=session.Name,PartnerName=partnerName,Type=type,Surname=typeSurname,Price=price,Expires=DateTime.UtcNow.AddMinutes(2)};
                    session.WeddingData=intent;
                }
                string title=type==0?$"Заключить брак с {System.Net.WebUtility.HtmlEncode(partnerName)}?":$"Расторгнуть брак с {System.Net.WebUtility.HtmlEncode(partnerName)}?";
                string surname=type==0?SurnameText(intent):"";
                Trigger.ClientEvent(player,"openDialog","Wedding:"+intent.Token,$"{title}<br/>Стоимость: {Wallet.Format(price)}$<br/>{surname}");
            }
            catch(Exception e){Log.Write($"Wedding dialog failed: {e.GetType().Name}");}
        }

        private static string SurnameText(WeddingData intent)
        {
            if(intent.Surname==2)return "Оба сохраняют свои фамилии.";
            string from=intent.Surname==0?intent.PartnerName:intent.PayerName;
            string to=intent.Surname==0?intent.PayerName:intent.PartnerName;
            var parts=to?.Split('_');
            return parts?.Length==2?$"{System.Net.WebUtility.HtmlEncode(from)} принимает фамилию {System.Net.WebUtility.HtmlEncode(parts[1])}.":"Смена фамилии.";
        }

        // Client's existing dialog bridge forwards the callback string
        // unchanged. A random per-intent token prevents stale confirmations.
        public static void ConfirmPayer(ExtPlayer player,string token)
        {
            WeddingData intent;
            lock(IntentGate)
            {
                intent=ActiveIntent(player.GetSessionData());
                if(intent==null||intent.Token!=token||intent.Payer!=player||intent.PayerAccepted)return;
                if(!CanUsePriest(player)||!Exact(player,intent.PayerUuid,intent.PayerName)){ClearIntent(intent);return;}
                if(intent.Type==0)
                {
                    if(!Near(player,intent.Partner)||!CanUsePriest(intent.Partner)||
                        !Exact(intent.Partner,intent.PartnerUuid,intent.PartnerName)||
                        player.GetCharacterData().WeddingUUID!=0||intent.Partner.GetCharacterData().WeddingUUID!=0||
                        ActiveIntent(intent.Partner.GetSessionData())!=null)
                    {
                        ClearIntent(intent);
                        Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Предложение уже недоступно.",3000);return;
                    }
                    intent.PayerAccepted=true;
                    intent.Partner.GetSessionData().WeddingData=intent;
                }
                else ClearIntent(intent);
            }
            if(intent.Type!=0){ExecuteDivorce(player,intent);return;}
            Trigger.ClientEvent(intent.Partner,"openDialog","Boda:"+intent.Token,
                $"Принять предложение о браке от {System.Net.WebUtility.HtmlEncode(intent.PayerName)}?<br/>{SurnameText(intent)}<br/>Расходы оплачивает инициатор.");
        }
        public static void ConfirmPartner(ExtPlayer player,string token)
        {
            WeddingData intent;
            lock(IntentGate)
            {
                intent=ActiveIntent(player.GetSessionData());
                if(intent==null||intent.Token!=token||intent.Type!=0||!intent.PayerAccepted||intent.Partner!=player)return;
                if(ActiveIntent(intent.Payer?.GetSessionData())!=intent||
                    !Exact(intent.Payer,intent.PayerUuid,intent.PayerName)||!Exact(player,intent.PartnerUuid,intent.PartnerName)||
                    !Near(intent.Payer,player)||!CanUsePriest(intent.Payer)||!CanUsePriest(player))
                {ClearIntent(intent);return;}
                ClearIntent(intent);
            }
            ExecuteMarriage(intent);
        }
        public static void CancelIntent(ExtPlayer player,string token,bool partnerStage)
        {
            lock(IntentGate)
            {
                var intent=ActiveIntent(player.GetSessionData());
                if(intent!=null&&intent.Token==token&&
                    (partnerStage?intent.PayerAccepted&&intent.Partner==player:!intent.PayerAccepted&&intent.Payer==player))ClearIntent(intent);
            }
        }

        private static bool WithCharacterRequests(int payer,int partner,Func<bool> action)
        {
            var held=new List<int>();
            try
            {
                foreach(int uuid in new[]{payer,partner}.Distinct().OrderBy(x=>x))
                {
                    if(uuid<=0||!Character.Load.Events.CharacterRequests.TryEnter(uuid))return false;
                    held.Add(uuid);
                    var login=Main.GetLoginFromUUID(uuid)?.ToLowerInvariant();
                    if(string.IsNullOrEmpty(login)||Players.Disconnect.Repository.SavingAccounts.IsActive(login))return false;
                }
                return action();
            }
            finally{foreach(int uuid in held)Character.Load.Events.CharacterRequests.Exit(uuid);}
        }

        private static void ExecuteMarriage(WeddingData intent)
        {
            var payer=intent.Payer;var partner=intent.Partner;
            try
            {
                WeddingResult result=null;
                bool ran=WithCharacterRequests(intent.PayerUuid,intent.PartnerUuid,()=>
                {
                    if(!CanUsePriest(payer)||!CanUsePriest(partner)||!Near(payer,partner)||
                        !Exact(payer,intent.PayerUuid,intent.PayerName)||!Exact(partner,intent.PartnerUuid,intent.PartnerName)||
                        payer.GetCharacterData().WeddingUUID!=0||partner.GetCharacterData().WeddingUUID!=0)return false;
                    result=Character.Change.Repository.CompleteMarriage(payer,partner,intent.PayerUuid,intent.PayerName,intent.PartnerUuid,intent.PartnerName,intent.Surname);
                    return true;
                });
                if(!ran||result==null||!result.Applied||!result.CachePublished)
                {
                    string message=result?.Unknown==true||result?.Applied==true
                        ?"Оформление брака требует сверки. Не повторяйте операцию.":"Брак не оформлен. Проверьте согласие, имена и средства.";
                    Notify.Send(payer,NotifyType.Warning,NotifyPosition.BottomCenter,message,4000);
                    if(partner?.GetCharacterData()?.UUID==intent.PartnerUuid)Notify.Send(partner,NotifyType.Warning,NotifyPosition.BottomCenter,message,4000);
                    return;
                }
                GameLog.Money($"player({result.PayerUuid})","system",result.Fee,"Wedding");
                Trigger.ClientEvent(payer,"client.charStore.Money",result.Cash);
                Notify.Send(payer,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.WeddingSuc,result.PartnerName),10000);
                Notify.Send(partner,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.WeddingSuc,result.PayerName),10000);
                NAPI.Chat.SendChatMessageToAll(LangFunc.GetText(LangType.Ru,DataName.SucWedding,Chars.Models.ChatColors.AMP,result.PartnerName,result.PayerName));
            }
            catch(Exception e){Log.Write($"Marriage confirmation failed: {e.GetType().Name}");}
        }

        private static void ExecuteDivorce(ExtPlayer payer,WeddingData intent)
        {
            try
            {
                WeddingResult result=null;ExtPlayer partner=null;bool solo=intent.Type==2;
                bool ran=WithCharacterRequests(intent.PayerUuid,intent.PartnerUuid,()=>
                {
                    if(!CanUsePriest(payer)||!Exact(payer,intent.PayerUuid,intent.PayerName)||
                        payer.GetCharacterData().WeddingUUID!=intent.PartnerUuid)return false;
                    partner=Main.GetPlayerByUUID(intent.PartnerUuid);
                    if(partner!=null&&!Exact(partner,intent.PartnerUuid,intent.PartnerName))return false;
                    if(partner==null&&(Main.PlayerUUIDToPlayerId.ContainsKey(intent.PartnerUuid)||
                        Main.PlayerIdToEntity.Values.Any(p=>p.GetCharacterData()?.UUID==intent.PartnerUuid)))return false;
                    // Requote if proximity changed, rather than charge a more
                    // expensive solo tariff without the current confirmation.
                    if(Near(payer,partner)==solo)return false;
                    result=Character.Change.Repository.CompleteDivorce(payer,partner,intent.PayerUuid,intent.PayerName,intent.PartnerUuid,intent.PartnerName,solo);
                    return true;
                });
                if(!ran||result==null||!result.Applied||!result.CachePublished)
                {
                    Notify.Send(payer,NotifyType.Warning,NotifyPosition.BottomCenter,result?.Unknown==true||result?.Applied==true
                        ?"Развод требует сверки. Не повторяйте операцию.":"Развод не оформлен. Проверьте данные и заново подтвердите стоимость.",4000);return;
                }
                GameLog.Money($"player({result.PayerUuid})","system",result.Fee,"Divorcio");
                Trigger.ClientEvent(payer,"client.charStore.Money",result.Cash);
                Notify.Send(payer,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouDivorced,result.PartnerName),10000);
                if(partner!=null&&Exact(partner,intent.PartnerUuid,intent.PartnerName))
                    Notify.Send(partner,NotifyType.Info,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YourDivorced,result.PayerName),10000);
            }
            catch(Exception e){Log.Write($"Divorce confirmation failed: {e.GetType().Name}");}
        }
    }
}
