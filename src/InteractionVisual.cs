using System;

namespace BaiyeRecirculatingLavatory
{
    internal static class InteractionVisual
    {
        // World-space, relative to the standing cell. U60 loop averages at .005 tiles/unit:
        // pelvis (+.862, .546), hands (+.323, .858). Artwork is 504x756 at 256 px/tile.
        internal const float SeatX = -.76f, SeatY = .40f;
        internal const float WashX = -.46f, WashY = .78f;
        internal static int Sand(float mass) => Math.Min(5, Math.Max(0, (int)Math.Ceiling(mass * 5f / 24f)));
        internal static int Mask(bool input, bool output, bool filter, bool wash) =>
            (input ? 1 : 0) | (output ? 2 : 0) | (filter ? 4 : 0) | (wash ? 8 : 0);
    }
}
