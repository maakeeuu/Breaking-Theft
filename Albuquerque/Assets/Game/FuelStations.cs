using UnityEngine;

namespace ABQ
{
    // Prefab coordinates use a 42 x 34 m lot with its entrance facing south.
    // The leading edge overlaps each road's paved shoulder by a few centimetres.
    internal static class FuelStations
    {
        static readonly Vector3[] sites =
        {
            new(267, -.039f, 342f),          // North of Piermont, west of Saul on the existing frontage
            new(-10730, -.039f, -3830f),     // Across the road and west of Jesse
            new(-1410, -.039f, -1775f),      // Menaul, west of A1A
            new(-12118, -.039f, -11128f)     // East of Los Pollos
        };

        internal static void Install(Transform parent)
        {
            var prefab = Resources.Load<GameObject>("Landmarks/SolMesa");
            if (!prefab) { Debug.LogError("Sol Mesa station prefab missing"); return; }
            foreach (var centre in sites)
            {
                var station = Object.Instantiate(prefab,parent,false);
                station.name = "Sol Mesa";
                station.transform.localPosition = centre;
            }
        }

        internal static bool OnLot(Vector3 p)
        {
            foreach (var centre in sites)
                if (Mathf.Abs(p.x-centre.x)<=21 && Mathf.Abs(p.z-centre.z)<=17) return true;
            return false;
        }

        internal static bool NearPump(Vector3 p)
        {
            foreach (var centre in sites)
            {
                var local = p-centre;
                if (Mathf.Abs(local.y)>.45f) continue;
                // Both outer lanes and the centre lane can reach a hose.
                float dx = Mathf.Abs(Mathf.Abs(local.x)-4);
                float dz = Mathf.Abs(Mathf.Abs(local.z+4)-2.8f);
                if (dx>=1.55f && dx<=4.2f && dz<=3.05f && dx*dx+dz*dz<=25) return true;
            }
            return false;
        }
    }
}
