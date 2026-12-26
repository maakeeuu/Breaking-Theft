using UnityEngine;

namespace ABQ
{
    internal sealed class DriverFallContact:MonoBehaviour
    {
        internal DriverFall Owner;
        void OnCollisionEnter(Collision hit)=>Owner?.Contact(hit,true,GetComponent<Rigidbody>());
        void OnCollisionStay(Collision hit)=>Owner?.Contact(hit,false,GetComponent<Rigidbody>());
    }
}
