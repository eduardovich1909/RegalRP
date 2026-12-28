namespace NeptuneEvo.MoneySystem
{
    public static class BalanceRules
    {
        // The current money table stores a signed 32-bit integer.
        public static bool TryChange(long current, long delta, out long next)
        {
            next = current;
            if (current < 0 || current > int.MaxValue || delta < -current || delta > int.MaxValue - current) return false;
            next = current + delta;
            return true;
        }
        public static bool TryAuctionCharge(int bid, out int total)
        {
            total = 0;
            long full = (long)bid + bid / 100;
            if (bid <= 0 || full > int.MaxValue) return false;
            total = (int)full;
            return true;
        }
        public static bool TryMultiply(int amount, int rate, out int total)
        {
            total = 0;
            long product = (long)amount * rate;
            if (amount <= 0 || rate <= 0 || product > int.MaxValue) return false;
            total = (int)product;
            return true;
        }
        public static bool TryTransfer(long source, long destination, long amount, out long newSource, out long newDestination)
        {
            newSource = source; newDestination = destination;
            if (amount <= 0 || amount > int.MaxValue ||
                !TryChange(source, -amount, out var a) || !TryChange(destination, amount, out var b)) return false;
            newSource = a; newDestination = b;
            return true;
        }
    }
}
