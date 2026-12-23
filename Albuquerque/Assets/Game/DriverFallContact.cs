using UnityEngine;

namespace ABQ
{
    internal sealed class DriverFallContact:MonoBehaviour
    {
        internal DriverFall Owner;
        void OnCollisionEnter(Collision hit)=>Owner?.Contact(hit);
    }
}
