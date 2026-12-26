using UnityEngine;

namespace ABQ
{
    // One surveyed Jesse parcel, south of the existing east-west road.
    // The local Blender front (-Z in Unity) is rotated toward the road.
    internal static class JesseHouseSite
    {
        internal static readonly Vector3 Centre = new(-10620f, 0, -3875.1f);
        internal static readonly Quaternion Facing = Quaternion.Euler(0, 180f, 0);
        // These are the union of the authored below-grade stair enclosure
        // and basement retaining walls. Not the entire garden or house lot.
        internal static readonly Rect[] Excavation =
        {
            WorldCut(.83f, 2.65f, 3f, 8.16f),
            WorldCut(2.12f, 6.32f, -1.67f, 5.37f)
        };
        static Rect WorldCut(float minX,float maxX,float minZ,float maxZ)
            => Rect.MinMaxRect(Centre.x-maxX,Centre.z-maxZ,Centre.x-minX,Centre.z-minZ);
        internal static bool AuthoredParcel(Vector3 world)
            => world.x>=Centre.x-23.5f&&world.x<=Centre.x+13.5f&&
               world.z>=Centre.z-15f&&world.z<=Centre.z+12f;
        internal static bool BelowGradeOpening(Vector3 world)
        {
            foreach(var r in Excavation)
                if(world.x>=r.xMin && world.x<=r.xMax && world.z>=r.yMin && world.z<=r.yMax)return true;
            return false;
        }
    }
}
