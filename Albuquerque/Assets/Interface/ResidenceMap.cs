using UnityEngine;

namespace ABQ
{
    // Bake the collision footprints once. +Z points right on both maps.
    internal sealed class ResidenceMap
    {
        const int Width = 1024, Height = 800;
        const float PixelsPerMetre = 120f;
        readonly Vector3 centre;
        public readonly Texture2D Plan;
        public const float Aspect = (float)Width / Height;

        public ResidenceMap()
        {
            var room = GameObject.Find("Collision");
            if (!room) return;
            var floor = room.transform.Find("Carpet");
            if (!floor) return;
            centre = floor.position;
            var pixels = new Color32[Width * Height];
            var plaster = new Color32(239, 237, 214, 255);
            var carpet = new Color32(63, 78, 70, 255);
            var upholstery = new Color32(135, 150, 136, 255);
            var edge = new Color32(195, 204, 184, 255);
            var seam = new Color32(81, 102, 88, 255);

            // Size and offsets are in each box's own X/Z plane, including the angled rocker.
            void Fill(BoxCollider box, Color32 colour, float inset = 0, float x = 0, float z = 0,
                      float width = 0, float depth = 0, bool round = false)
            {
                var t = box.transform;
                Vector3 p = t.TransformPoint(box.center + new Vector3(x, 0, z)) - centre;
                float a = t.eulerAngles.y * Mathf.Deg2Rad;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float w = ((width > 0 ? width : box.size.x) * .5f - inset) * PixelsPerMetre;
                float d = ((depth > 0 ? depth : box.size.z) * .5f - inset) * PixelsPerMetre;
                float u = Width * .5f + p.z * PixelsPerMetre, v = Height * .5f - p.x * PixelsPerMetre;
                float du = Mathf.Abs(c * d) + Mathf.Abs(s * w), dv = Mathf.Abs(s * d) + Mathf.Abs(c * w);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(u - du)), x1 = Mathf.Min(Width, Mathf.CeilToInt(u + du));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(v - dv)), y1 = Mathf.Min(Height, Mathf.CeilToInt(v + dv));
                for (int j = y0; j < y1; j++)
                    for (int i = x0; i < x1; i++)
                    {
                        float dx = v - j, dz = i - u;
                        if (round ? dx * dx + dz * dz <= w * w :
                            Mathf.Abs(dx * c - dz * s) <= w && Mathf.Abs(dx * s + dz * c) <= d)
                            pixels[j * Width + i] = colour;
                    }
            }

            var ground = floor.GetComponent<BoxCollider>();
            if (!ground) return;
            Fill(ground, carpet, .34f);
            // Woven rug, entry door and window offsets follow SourceArt/Recipes/house.py.
            Fill(ground, seam, x: -.53f, z: 1.15f, width: 1.93f, depth: 2.88f);
            Fill(ground, carpet, .035f, x: -.53f, z: 1.15f, width: 1.93f, depth: 2.88f);
            Fill(ground, seam, .105f, x: -.53f, z: 1.15f, width: 1.93f, depth: 2.88f);
            foreach (var box in room.GetComponentsInChildren<BoxCollider>())
            {
                if (box == ground) continue;
                switch (box.name)
                {
                    case "East":
                    case "West":
                    case "Dining threshold":
                    case "South window":
                        Fill(box, plaster);
                        if (box.name == "Dining threshold") Fill(box, seam, width: 1.8f, depth: .12f);
                        if (box.name == "South window") Fill(box, seam, width: 3.2f, depth: .12f);
                        if (box.name == "East") Fill(box, seam, z: -2.27f, width: .14f, depth: .95f);
                        break;
                    case "Entry plant":
                        Fill(box, edge, round: true);
                        Fill(box, seam, .055f, round: true);
                        Fill(box, upholstery, .14f, round: true);
                        break;
                    default:
                        Fill(box, edge);
                        Fill(box, upholstery, .045f);
                        if (box.name == "Couch" || box.name == "South sofa")
                        {
                            bool couch = box.name == "Couch";
                            for (int k = -1; k <= 1; k++)
                                Fill(box, seam, x: couch ? -.08f : k * .603f, z: couch ? k * .72f : .08f,
                                     width: couch ? .71f : .56f, depth: couch ? .68f : .61f);
                        }
                        else if (box.name == "Hutch")
                            for (int k = -1; k <= 1; k++)
                                Fill(box, seam, width: .4f, depth: .6f, z: k * .65f);
                        else if (box.name == "Rocker" || box.name == "Chair")
                            Fill(box, seam, .12f, z: -.045f);
                        else if (box.name == "Lamp north" || box.name == "Lamp south")
                            Fill(box, plaster, .09f, x: -.052f, round: true);
                        else if (box.name == "Hearth" || box.name == "Coffee table")
                            Fill(box, seam, .11f);
                        break;
                }
            }
            Plan = new Texture2D(Width, Height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            Plan.SetPixels32(pixels);
            Plan.Apply(true, true);
        }

        public Vector2 Position(Rect area, Vector3 world)
        {
            Vector3 delta = world - centre;
            return area.center + new Vector2(delta.z, delta.x) * (area.width * PixelsPerMetre / Width);
        }
    }
}
