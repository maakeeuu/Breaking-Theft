using UnityEngine;
namespace ABQ.Wildlife
{
    // Add to any new roof, wire or fence. Position denotes the feet, not the body.
    public sealed class BirdPerch:MonoBehaviour
    {
        public enum Support { Ground, Roof, Wire, Pole, Fence }
        public Support surface=Support.Roof;
        [Range(.05f,2)] public float availableSpan=.4f;
        public bool allowCrow=true,allowPigeon=true;
        internal bool Suitable(bool crow)=>crow?allowCrow:allowPigeon;
    }
}
