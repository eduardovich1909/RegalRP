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
        private static bool HasCurrentCharacter(ExtPlayer player, int actor)
        {
            if(player==null||!player.Exists)return false;
            var character=player.GetCharacterData();
            var session=player.GetSessionData();
            return actor>0&&character?.UUID==actor&&character.IsSpawned&&session?.IsConnect==true&&session.LoggedIn&&ReferenceEquals(Main.GetPlayerByUUID(actor),player);
        }

        // A read-only spawn prewarm. Do not send gallery metadata at character
        // load (before authoritative selection); bind to an exact native request.
        public static void Load(ExtPlayer player, int actor, int requestId)
        {
            if(player==null||!player.Exists||!GalleryRules.IsRequestId(requestId))return;
            void Error(){if(player.Exists)Trigger.ClientEvent(player,"client.phone.gallery.error",requestId,actor);}
            try
            {
                var session=player.GetSessionData();
                if(!HasCurrentCharacter(player,actor)||!session.GalleryReadRequests.TryStart(Environment.TickCount64,out _))
                {Error();return;}
                lock(Character.Change.Repository.Gate)
                {
                    var phoneData=player.getPhoneData();
                    if(!HasCurrentCharacter(player,actor)||!ReferenceEquals(player.GetSessionData(),session)||phoneData?.Gallery==null)
                    {Error();return;}
                    Trigger.ClientEvent(player,"client.phone.initGallery",requestId,actor,phoneData.GalleryScope,JsonConvert.SerializeObject(phoneData.Gallery));
                }
            }
            catch(Exception){Error();}
        }

        public static void AddGallery(ExtPlayer player, string link, int actor, string scope)
        {
            if(!GalleryRules.IsPhotoLink(link))return;
            lock(Character.Change.Repository.Gate)
            {
                if(!HasCurrentCharacter(player,actor))return;
                var phoneData=player.getPhoneData();
                if(phoneData?.IsOpen!=true||phoneData.Gallery==null||!string.Equals(phoneData.GalleryScope,scope,StringComparison.Ordinal))return;
                if(phoneData.Gallery.Count>=GalleryRules.Capacity)
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"На телефоне нет места",3000);
                    return;
                }
                // The camera uploader returns a direct Imgur link. This does not
                // prove who uploaded it upstream; the gallery itself is character-owned.
                if(GalleryRules.TryAdd(phoneData.Gallery,link,DateTime.UtcNow,out var photo))
                    Trigger.ClientEvent(player,"client.phone.pushGallery",actor,phoneData.GalleryScope,JsonConvert.SerializeObject(photo));
            }
        }
        public static void DellGallery(ExtPlayer player, string link, int requestId, int actor, string scope)
        {
            if(!GalleryRules.IsRequestId(requestId)||!GalleryRules.IsStoredLink(link))return;
            lock(Character.Change.Repository.Gate)
            {
                if(!HasCurrentCharacter(player,actor))return;
                var phoneData=player.getPhoneData();
                if(phoneData==null||!string.Equals(phoneData.GalleryScope,scope,StringComparison.Ordinal))return;
                var accepted=phoneData.IsOpen&&GalleryRules.TryDelete(phoneData.Gallery,link);
                // Confirm only the mutation of this character's authoritative
                // gallery. Existing Phone.SaveSettings persists the list.
                Trigger.ClientEvent(player,"client.phone.galleryDeleteAccepted",requestId,link,accepted,actor,phoneData.GalleryScope);
            }
        }
    }
}
