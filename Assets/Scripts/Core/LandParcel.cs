namespace BuildATower
{
    public enum LandSide
    {
        Left,
        Right
    }

    public sealed class LandParcel
    {
        public const int StarterMinX = -40;
        public const int StarterMaxX = 50;
        public const int SectionWidth = 20;

        public static LandParcel Current { get; private set; } = new LandParcel();

        public int MinX { get; private set; } = StarterMinX;
        public int MaxX { get; private set; } = StarterMaxX;
        public int PurchaseCount { get; private set; }

        public static void ResetToStarter() => Current = new LandParcel();

        public static void RestoreFromSave(bool present, int minX, int maxX, int purchaseCount)
        {
            if (!present)
            {
                ResetToStarter();
                return;
            }

            Current.Restore(minX, maxX, purchaseCount);
        }

        public bool ContainsX(int x) => x >= MinX && x <= MaxX;

        public bool ContainsSpan(int minX, int maxX) =>
            minX <= maxX && ContainsX(minX) && ContainsX(maxX);

        public void ExpandLeft()
        {
            MinX -= SectionWidth;
            PurchaseCount++;
        }

        public void ExpandRight()
        {
            MaxX += SectionWidth;
            PurchaseCount++;
        }

        public void Restore(int minX, int maxX, int purchaseCount)
        {
            if (minX > maxX || purchaseCount < 0)
            {
                MinX = StarterMinX;
                MaxX = StarterMaxX;
                PurchaseCount = 0;
                return;
            }

            MinX = minX;
            MaxX = maxX;
            PurchaseCount = purchaseCount;
        }
    }
}