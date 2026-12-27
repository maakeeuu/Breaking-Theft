using System;
using UnityEngine;

namespace ABQ
{
    // Both characters use the same gait solver. Look up the supporting solid,
    // including thin finishes, instead of guessing the room from player height.
    internal sealed class Footsteps
    {
        internal enum Surface { Carpet, Wood, Tile, Concrete, Asphalt, Gravel, Grass, Metal }
        const int Variations = 4;
        const int MaterialCount = (int)Surface.Metal + 1;
        readonly AudioClip[,] bank = new AudioClip[MaterialCount, Variations];
        readonly int[] last = new int[MaterialCount];
        Collider previous;
        string solid;

        internal void Load()
        {
            foreach (Surface material in Enum.GetValues(typeof(Surface)))
            {
                string path = "Steps/" + material.ToString().ToLowerInvariant() + "_";
                last[(int)material] = -1;
                for (int i = 0; i < Variations; ++i)
                    bank[(int)material, i] = Resources.Load<AudioClip>(path + i);
            }
        }

        internal AudioClip Pick(FootContactReadout foot, System.Random rng, out float gain)
        {
            if (previous != foot.Collider)
            {
                previous = foot.Collider;
                solid = previous.name;
            }
            Surface material = At(solid, foot.SolePoint, foot.Surface);
            gain = material switch
            {
                Surface.Carpet => .77f, Surface.Grass => .78f,
                Surface.Gravel => .89f, Surface.Metal => .92f, _ => 1f
            };
            int row = (int)material;
            int i = last[row] < 0 ? rng.Next(Variations) : (last[row] + 1 + rng.Next(Variations-1)) % Variations;
            for (int j = 0; j < Variations; j++, i = (i + 1) % Variations)
            {
                var clip = bank[row, i];
                if (!clip) continue;
                last[row] = i;
                return clip;
            }
            return null;
        }

        internal static Surface At(string name, Vector3 p, FootSurfaceKind kind)
        {
            switch (name)
            {
                // White residence. The front path and the gravel share one box.
                case "Carpet": case "Floor Corridor": case "Floor Nursery": case "Floor Junior":
                case "Floor Bedroom": case "Floor Closet": case "COL_Floor": return Surface.Carpet;
                case "Floor Dining": case "Floor Den": case "Floor hatch": return Surface.Wood;
                case "Floor Kitchen": case "Floor Bath": case "COL_LobbySlab": return Surface.Tile;
                case "Floor front":
                    if (Mathf.Abs(p.x - 3.63f) <= .525f && Mathf.Abs(p.z + 5f) <= .38f) return Surface.Carpet;
                    return p.x >= 2.95f && p.z >= -9.22f ? Surface.Concrete : Surface.Gravel;
                case "Floor east": case "Overhead crawl soil": case "COL_RearApron": return Surface.Gravel;
                case "Launch ramp deck": return Surface.Metal;
                case "Sol Mesa forecourt": return Surface.Asphalt;
                case "Sol Mesa pump apron": return Surface.Concrete;
                case "COL_Apron": case "COL_ServiceLane-1": case "COL_ServiceLane1":
                case "Road collision": return Surface.Asphalt;
                case "MCOL_JesseLawn": return Surface.Grass;
                case "COL_TunnelSlab":
                    // A1A drainage grates and track rails sit on a single concrete slab.
                    var q = p - CityBuildings.CarWashCentre;
                    bool drains = Mathf.Abs(q.x) <= 23.95f &&
                        (Mathf.Abs(q.z - 1.03f) <= .10f || Mathf.Abs(q.z - 5.57f) <= .10f);
                    bool track = Mathf.Abs(q.x) <= 23.7f && (Mathf.Abs(q.z - 2.38f) <= .15f ||
                        Mathf.Abs(Mathf.Abs(q.z - 2.38f) - .26f) <= .023f);
                    return drains || track ? Surface.Metal : Surface.Concrete;
                case "COL_EXT_floor": case "COLM_EXT_floor":
                    return PollosSite.InsideLocal(p-CityBuildings.LosPollosCentre) ? Surface.Tile : Surface.Concrete;
                case "COL_EXT_annex_floor": return Surface.Tile;
                case "Open world ground":
                    if (CityBuildings.LosPollosParking(p)) return Surface.Asphalt;
                    if (RoadNetwork.IsPaved(p)) return Surface.Asphalt;
                    if (p.x >= -55 && p.x <= 60 && p.z >= -29.65f && p.z <= -15.65f)
                    {
                        if (Mathf.Abs(p.x - 3.31f) <= .245f && Mathf.Abs(p.z + 16.3f) <= .165f)
                            return Surface.Metal;
                        return p.z >= -28 && p.z < -17.92f ? Surface.Asphalt : Surface.Concrete;
                    }
                    return Street.IsDustSurface(p) ? Surface.Gravel : Surface.Concrete;
            }

            bool Has(string part) => name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
            if (name.StartsWith("COL_Finish_", StringComparison.Ordinal) ||
                name.StartsWith("COL_Floor_", StringComparison.Ordinal))
            {
                // Jesse's area rugs have no separate collider. The family rug is rotated 90 degrees.
                var local = Quaternion.Inverse(JesseHouseSite.Facing) * (p - JesseHouseSite.Centre);
                if (Has("_Living") && Mathf.Abs(local.x + 2.64f) <= 1.52f && Mathf.Abs(local.z - 2.30f) <= 1.32f ||
                    Has("_Family") && Mathf.Abs(local.x + 2.73f) <= 1.32f && Mathf.Abs(local.z - 7.40f) <= 1.75f)
                    return Surface.Carpet;
                if (Has("Garage") || Has("Basement")) return Surface.Concrete;
                return Has("Kitchen") || Has("Bath") || Has("Laundry") ? Surface.Tile : Surface.Wood;
            }
            if (name.StartsWith("COL_A1A_LotSlab_", StringComparison.Ordinal))
            {
                // The three concrete detailing areas share their colliders with parking asphalt.
                var lot = p - CityBuildings.CarWashCentre;
                bool concrete = lot.x >= -32.3f && lot.x <= -24.5f && Mathf.Abs(lot.z) <= 6.67f ||
                    lot.x >= 25 && lot.x <= 31 && lot.z >= -14.04f && lot.z <= -7.40f ||
                    lot.x >= -21 && lot.x <= 18.5f && lot.z >= 7.60f && lot.z <= 13.50f;
                return concrete ? Surface.Concrete : Surface.Asphalt;
            }
            if (Has("asphalt")) return Surface.Asphalt;
            if (Has("Utility") || Has("Tread_") || Has("COL_Stair_")) return Surface.Wood;
            if (Has("soil")) return Surface.Gravel;
            return kind switch
            {
                FootSurfaceKind.Wood or FootSurfaceKind.Tread => Surface.Wood,
                FootSurfaceKind.Loose => Surface.Gravel, FootSurfaceKind.Metal => Surface.Metal,
                FootSurfaceKind.Grass => Surface.Grass, _ => Surface.Concrete
            };
        }
    }
}
