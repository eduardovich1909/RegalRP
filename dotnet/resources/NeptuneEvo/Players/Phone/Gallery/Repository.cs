using System;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.Handles;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Players.Phone.Gallery
{
    public class Repository
    {
        private static bool HasCurrentCharacter(ExtPlayer player)
        {
            if(player==null||!player.Exists)return false;
            var character=player.GetCharacterData();
            var session=player.GetSessionData();
            return character?.IsSpawned==true&&session?.IsConnect==true&&ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player);
        }

        public static void AddGallery(ExtPlayer player, string link)
        {
            if(!GalleryRules.IsPhotoLink(link))return;
            lock(Character.Change.Repository.Gate)
            {
                if(!HasCurrentCharacter(player))return;
                var phoneData=player.getPhoneData();
                if(phoneData?.IsOpen!=true||phoneData.Gallery==null)return;
                if(phoneData.Gallery.Count>=GalleryRules.Capacity)
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"На телефоне нет места",3000);
                    return;
                }
                // The camera uploader returns a direct Imgur link. This does not
                // prove who uploaded it upstream; the gallery itself is character-owned.
                if(GalleryRules.TryAdd(phoneData.Gallery,link,DateTime.UtcNow,out var photo))
                    Trigger.ClientEvent(player,"client.phone.pushGallery",JsonConvert.SerializeObject(photo));
            }
        }
        public static void DellGallery(ExtPlayer player, string link, int requestId)
        {
            if(!GalleryRules.IsRequestId(requestId)||!GalleryRules.IsStoredLink(link))return;
            lock(Character.Change.Repository.Gate)
            {
                if(!HasCurrentCharacter(player))return;
                var phoneData=player.getPhoneData();
                if(phoneData==null)return;
                var accepted=phoneData.IsOpen&&GalleryRules.TryDelete(phoneData.Gallery,link);
                // Confirm only the mutation of this character's authoritative
                // gallery. Existing Phone.SaveSettings persists the list.
                Trigger.ClientEvent(player,"client.phone.galleryDeleteAccepted",requestId,link,accepted);
            }
        }
    }
}
