using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NeptuneEvo.Players.Phone.Gallery
{
    public static class GalleryRules
    {
        public const int Capacity = 25;
        private static readonly Regex DirectImage = new Regex(@"\Ahttps://i\.imgur\.com/[A-Za-z0-9]{1,64}\.(?:jpg|jpeg|png|gif|webp)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public static bool IsStoredLink(string value) => !string.IsNullOrEmpty(value) && value.Length <= 2048;
        public static bool IsPhotoLink(string value) => IsStoredLink(value) && DirectImage.IsMatch(value);
        public static bool IsRequestId(int requestId) => requestId > 0;
        private static bool HasLink(List<object> row, string link) => row != null && row.Count > 0 && row[0] is string value && string.Equals(value,link,StringComparison.Ordinal);
        public static bool TryAdd(List<List<object>> gallery, string link, DateTime time, out List<object> photo)
        {
            photo=null;
            if(gallery==null || !IsPhotoLink(link) || gallery.Count>=Capacity || gallery.Exists(row=>HasLink(row,link)))return false;
            photo=new List<object>{link,time};gallery.Add(photo);return true;
        }
        // An existing link can be removed even when obsolete/unsafe as a remote
        // image. Exact value match in *this* player's list only. Remove legacy
        // duplicate entries of the same logical photo, never arbitrary host data.
        public static bool TryDelete(List<List<object>> gallery, string link) => gallery!=null&&IsStoredLink(link)&&gallery.RemoveAll(row=>HasLink(row,link))>0;
    }
}
