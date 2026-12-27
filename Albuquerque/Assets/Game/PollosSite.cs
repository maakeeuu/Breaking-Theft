using UnityEngine;
namespace ABQ
{
    internal static class PollosSite
    {
        internal const string RootName = "Los Pollos Hermanos site";
        internal static bool InsideLocal(Vector3 p)
        {
            float x=Mathf.Abs(p.x);
            if(p.y<.04f || p.y>=2.96f)return false;
            // Roofed stock extension shares an open aperture with the kitchen;
            // overlap the interior tests just at that aperture, never over the lot.
            if(p.z>18.07f && p.z<20.39f && p.x> -1.745f && p.x<1.345f)return true;
            return x<7.15f && p.z> -4.92f && p.z<18.13f &&
                   !(p.z< -3.48f && x>=1.70f && x<=5.2f);
        }
        // The BOH swing envelope has one continuous +.115m support. A Unity
        // CharacterController's .18m automatic stair probe may otherwise raise
        // its whole capsule against the end of the moving thin leaf during an
        // immediate left turn. This flat local aisle has no step to climb.
        internal static bool FlatBoHDoorAisle(Vector3 worldFeet)
        {
            var p=worldFeet-CityBuildings.LosPollosCentre;
            if(p.y<.085f||p.y>.34f||Mathf.Abs(p.z-9.35f)>1.65f||Mathf.Abs(p.x-4.521f)>1.65f)return false;
            float dx=p.x-4.521f,dz=p.z-9.35f;
            return dx*dx+dz*dz<=1.65f*1.65f;
        }
        internal static void Install(Transform parent, Vector3 centre)
        {
            var prefab = Resources.Load<GameObject>("Landmarks/LosPollos");
            if (!prefab) { Debug.LogError("Missing baked Los Pollos prefab. Run PollosBake.Bake before building."); return; }
            var go = Object.Instantiate(prefab,parent,false);
            go.name=RootName;
            go.transform.localPosition=centre;
        }
    }
}