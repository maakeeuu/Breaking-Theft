using UnityEngine;
namespace ABQ.Wildlife
{
    // Attach to new parks, urban blocks and landmark parcels. The manager
    // samples actual exterior surfaces within the habitat, not empty air.
    public sealed class BirdHabitat:MonoBehaviour
    {
        [Range(4,22)] public float perchSpacing=7;
        [Range(3,14)] public int groundSamples=8;
        public bool allowCrow=true,allowPigeon=true;
    }
}
