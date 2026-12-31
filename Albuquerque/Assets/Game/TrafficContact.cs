using UnityEngine;

namespace ABQ
{
    public sealed class TrafficContact : MonoBehaviour
    {
        Traffic.Agent car;
        internal void Bind(Traffic.Agent owner)=>car=owner;
        internal bool Dynamic=>car!=null && car.Crashed;
        internal Traffic.Agent Car=>car;
        void OnCollisionEnter(Collision hit)=>car?.Collision(hit);
    }
}
