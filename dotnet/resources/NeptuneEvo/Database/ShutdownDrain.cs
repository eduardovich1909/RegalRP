using System;
using System.Threading.Tasks;

namespace NeptuneEvo.Database
{
    // Bounded wait: two consecutive quiet observations, no successful exit if a
    // pending write, failing required save or inspection exception remains.
    public static class ShutdownDrain
    {
        public static async Task<bool> WaitAsync(Func<bool> isQuiet, Func<Task> delay, int maxPolls)
        {
            if (maxPolls < 2) throw new ArgumentOutOfRangeException(nameof(maxPolls));
            int quiet = 0;
            for (int i = 0; i < maxPolls; i++)
            {
                bool empty;
                try { empty = isQuiet(); } catch { empty = false; }
                quiet = empty ? quiet + 1 : 0;
                if (quiet >= 2) return true;
                if (i + 1 < maxPolls) await delay().ConfigureAwait(false);
            }
            return false;
        }
    }
}
