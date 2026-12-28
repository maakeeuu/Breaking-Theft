using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // Reusable two-sided pedestrian leaf for authored landmark hinges;
    // geometry and existing independently breakable glass stay intact.
    public sealed class SaulOfficeDoor : MonoBehaviour
    {
        static readonly List<SaulOfficeDoor> active = new();
        [SerializeField] string doorId;
        [SerializeField] Vector3 alongClosed;
        [SerializeField] float width, thickness, openAngle;
        Quaternion closed;
        PhysicalSwingDoor swing;
        SchoolDoorHinge authored;
        public string DoorId => doorId;
        public float Angle => swing!=null?swing.Angle:0;
        public float OpenAngle => openAngle;
        public float Width => width;
        public Vector3 ClosedCenter => transform.parent.TransformPoint(transform.localPosition + closed * alongClosed * (width*.5f));

        // Called only during prefab bake; all dimensions are real metres.
        public void Configure(string id, Vector3 along, float leafWidth, float leafThickness, float swing)
        {
            doorId=id; alongClosed=along.normalized; width=leafWidth; thickness=leafThickness; openAngle=swing;
        }
        void Awake()
        {
            closed=transform.localRotation;
            float limit=Mathf.Clamp(Mathf.Abs(openAngle)+8f,75f,110f);
            authored=GetComponent<SchoolDoorHinge>();
            swing=authored ? new PhysicalSwingDoor(transform,alongClosed,width,thickness,
                limit,limit,GetComponent<BoxCollider>())
                : new PhysicalSwingDoor(transform,alongClosed,width,thickness,limit,limit);
        }
        void OnEnable(){if(!active.Contains(this))active.Add(this);}
        void OnDisable(){active.Remove(this);}

        internal static bool TickAll(Transform player,Vector3 velocity,float radius,float dt)
        {
            bool moved=false;
            foreach(var door in active)if(door)moved|=door.swing!=null && door.swing.Tick(player,velocity,radius,dt);
            return moved;
        }
        internal static bool Owns(Collider c)
        {
            if(!c) return false;
            foreach(var door in active)if(door && c.transform.IsChildOf(door.transform))return true;
            return false;
        }
        // A moving leaf's contact point, not the closed doorway in world space.
        // Model origins for landmarks are at hinge-foot height on every floor.
        internal static void FindLatch(Passage.PalmIntent intent)
        {
            foreach(var leaf in active)
            {
                if(!leaf || Mathf.Abs(leaf.Angle)>74 || (leaf.transform.position-intent.Feet).sqrMagnitude>5.3f)continue;
                var along=leaf.alongClosed;
                bool gate=leaf.doorId!=null && leaf.doorId.Contains("GATE");
                float inset=gate?.060f:.155f; // latch keeper or centre of 10cm lever
                intent.Offer(leaf.transform,along,leaf.width-inset,1.02f,
                    leaf.thickness*.5f+.026f,Mathf.Abs(leaf.Angle));
            }
        }

    }
}


