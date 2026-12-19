namespace BaiyeRecirculatingLavatory
{
    internal enum VisitBlock { Ready, Disabled, Busy, Reserved, CleanWater, WasteCapacity }
    internal enum Outlet { Missing, Rebuilding, NoSink, Routed }
    internal static class VisitRules
    {
        internal static Outlet Classify(bool pipe, bool? hasSink) =>
            !pipe ? Outlet.Missing : !hasSink.HasValue ? Outlet.Rebuilding :
            hasSink.Value ? Outlet.Routed : Outlet.NoSink;

        internal static bool RoomForVisit(float free, float pee) => free + 0.0001f >= Reserve + pee;

        internal const float FilterWatts = 30f;
        internal const float FilterKgPerSecond = 1.25f;
        internal const float WaterPerStep = 5f;
        internal const float Reserve = 2 * WaterPerStep;

        internal static float MakeUp(float clean, float available, float limit) =>
            System.Math.Max(0f, System.Math.Min(limit, System.Math.Min(available, Reserve - clean)));

        internal const float CleanCapacity = 24f;
        // Make room only for the next payable batch. Never discharge the visit reserve.
        internal static float Overflow(float clean, float incoming) =>
            System.Math.Max(0f, System.Math.Min(clean - Reserve, clean + incoming - CleanCapacity));

        internal static float Processable(float clean, float requested) =>
            System.Math.Max(0f, System.Math.Min(requested, CleanCapacity - clean));

        internal const float DirtPerKg = 0.04f;

        // clean is measured after the pipe accepted its actual share.
        internal static void Split(float clean, float paid, out float recovered, out float dirt)
        {
            recovered = Processable(clean, paid);
            dirt = paid * DirtPerKg + (paid - recovered);
        }

        internal static VisitBlock Evaluate(bool enabled, bool busy, bool reserved, bool enoughWater, bool enoughRoom)
        {
            if (!enabled) return VisitBlock.Disabled;
            if (busy) return VisitBlock.Busy;
            if (reserved) return VisitBlock.Reserved;
            if (!enoughWater) return VisitBlock.CleanWater;
            if (!enoughRoom) return VisitBlock.WasteCapacity;
            return VisitBlock.Ready;
        }
    }
}
