using UnityEngine;
using Vehicles;

namespace AirstrikeMod
{
    public class GraphicDataOverlayPerRot : GraphicDataRGB
    {
        public Vector3? drawOffsetNorthEast;
        public Vector3? drawOffsetSouthEast;
        public Vector3? drawOffsetSouthWest;
        public Vector3? drawOffsetNorthWest;

        /// <summary>Indexed by Rot8.AsInt: cardinals 0-3, then NE, SE, SW, NW.</summary>
        public Vector3? OffsetFor(int rot8) => rot8 switch
        {
            0 => drawOffsetNorth,
            1 => drawOffsetEast,
            2 => drawOffsetSouth,
            3 => drawOffsetWest,
            4 => drawOffsetNorthEast,
            5 => drawOffsetSouthEast,
            6 => drawOffsetSouthWest,
            7 => drawOffsetNorthWest,
            _ => null
        };
    }
}
