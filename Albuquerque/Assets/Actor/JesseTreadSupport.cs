using UnityEngine;

namespace ABQ
{
    // Actor/motor contact retrofit for the four author-measured flights only.
    // The existing prefab (including its original Blender export and shot
    // geometry) stays byte-identical. Install once in the normal site factory.
    internal sealed class JesseTreadSupport : MonoBehaviour
    {
        internal GaitStairInfo Flight;
        internal static void Install(Transform site)
        {
            var boxes=site.GetComponentsInChildren<BoxCollider>(true);
            foreach(var ramp in boxes)
            {
                if(!ramp.enabled||ramp.isTrigger||!GaitTerrain.SurveyJesseRamp(ramp,out var profile,out float width))
                    continue;
                // The authored Jesse origin and the imported proxy have unit scale;
                // physical sizes are surveyed in world units before parenting.
                // Keep the staircase hollow underneath, same solid range as actual
                // closed riser plus the 160mm stringer depth in author_jesse_interior.
                float nose=.004f, thickness=profile.Rise+.16f;
                var rotation=Quaternion.LookRotation(profile.Uphill,Vector3.up);
                profile.Discrete=true;
                for(int i=0;i<profile.Count;i++)
                {
                    var o=new GameObject("PhysicalTread_"+ramp.name+"_"+(i+1));
                    o.layer=ramp.gameObject.layer;
                    var centre=profile.Start+profile.Uphill*(profile.Depth*(i+.5f)-nose*.5f)
                        +Vector3.up*((i+1)*profile.Rise-thickness*.5f);
                    o.transform.SetPositionAndRotation(centre,rotation);
                    o.transform.SetParent(site,true);
                    var box=o.AddComponent<BoxCollider>();
                    box.size=new Vector3(width+.008f,thickness,profile.Depth+nose);
                    box.sharedMaterial=ramp.sharedMaterial;
                    var contact=o.AddComponent<JesseTreadSupport>();
                    profile.Index=i;contact.Flight=profile;
                }
                // Do not leave a second hidden collision/shot surface over the
                // steps. Keep the transform only as a stable flight identity.
                ramp.enabled=false;
            }
        }
    }
}
