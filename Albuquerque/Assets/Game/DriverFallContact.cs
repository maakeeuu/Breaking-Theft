using UnityEngine;

namespace ABQ
{
    internal sealed class DriverFallContact:MonoBehaviour
    {
        internal DriverFall Owner;
        internal Rigidbody Limb;internal CapsuleCollider Shape;
        void OnCollisionEnter(Collision hit)=>Owner?.Contact(hit,true,Limb,Shape);
        void OnCollisionStay(Collision hit)=>Owner?.Contact(hit,false,Limb,Shape);
    }
}
