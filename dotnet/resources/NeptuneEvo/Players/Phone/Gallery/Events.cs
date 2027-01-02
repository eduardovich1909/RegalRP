using GTANetworkAPI;
using NeptuneEvo.Handles;

namespace NeptuneEvo.Players.Phone.Gallery
{
    public class Events : Script
    {
        [RemoteEvent("server.phone.gallery.load")]
        public void LoadGallery(ExtPlayer player, int actor, int requestId) =>
            Repository.Load(player, actor, requestId);

        [RemoteEvent("server.phone.addGallery")]
        public void AddGallery(ExtPlayer player, string link, int actor, string scope) =>
            Repository.AddGallery(player, link, actor, scope);

        [RemoteEvent("server.phone.dellGallery")]
        public void DellGallery(ExtPlayer player, string link, int requestId, int actor, string scope) =>
            Repository.DellGallery(player, link, requestId, actor, scope);
    }
}