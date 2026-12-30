using System.Collections.Generic;

namespace NeptuneEvo.Players.Phone.Cars
{
    // One world traversal per list build, with the original fail-closed
    // semantics: zero handles means absent; two entries are ambiguous even
    // if identical. Keys are canonicalized by the existing plate policy.
    internal sealed class NativePlateSnapshot<T> where T : class
    {
        private readonly Dictionary<string, T> entries = new Dictionary<string, T>(System.StringComparer.Ordinal);
        private readonly HashSet<string> ambiguous = new HashSet<string>(System.StringComparer.Ordinal);

        internal void Add(string canonicalPlate, T vehicle)
        {
            if (string.IsNullOrEmpty(canonicalPlate) || vehicle == null) return;
            if (entries.ContainsKey(canonicalPlate)) ambiguous.Add(canonicalPlate);
            else entries.Add(canonicalPlate, vehicle);
        }

        internal bool Matches(string canonicalPlate, T registered)
        {
            if (string.IsNullOrEmpty(canonicalPlate) || ambiguous.Contains(canonicalPlate)) return false;
            if (!entries.TryGetValue(canonicalPlate, out var live)) return registered == null;
            return ReferenceEquals(live, registered);
        }
    }
}
