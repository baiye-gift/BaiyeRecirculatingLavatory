using System;

namespace BaiyeRecirculatingLavatory
{
    internal static class WaterLevelVisual
    {
        internal const int MaximumKilograms = 24;
        // Two windows into the same inventory. The first visit fills the float tank.
        internal const int Reserve = 10;
        internal static bool Visible(int level, int symbol) =>
            symbol == Math.Min(level, Reserve) || (level > Reserve && symbol == level);
        private const float Epsilon = 0.0001f;

        internal static int ForMass(float kilograms)
        {
            return Math.Max(0, Math.Min(MaximumKilograms, (int)Math.Floor(kilograms + Epsilon)));
        }
    }
}
