using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // First city slice landmarks. These are deliberately compact facade blocks
    // with real road-facing entrances so the route can be played before the
    // detailed interiors are authored.
    internal sealed class CityBuildings : System.IDisposable
    {
        readonly GameObject root = new("Albuquerque landmarks");
        readonly List<GameObject> generated = new();
        readonly List<Material> materials = new();
        readonly Material wall, roof, glass, asphalt, pavement, accent;

        internal CityBuildings()
        {
            wall = MakeMaterial("ABQ Landmark Wall", Find("WhiteHouse"), new Color(.82f, .79f, .70f));
            roof = MakeMaterial("ABQ Landmark Roof", Find("Street__FtTar"), new Color(.10f, .11f, .12f));
            glass = MakeMaterial("ABQ Landmark Glass", Find("Street__FtTar"), new Color(.035f, .07f, .09f));
            asphalt = Find("Street__FtTar");
            pavement = Find("Street__FtPave");
            accent = MakeMaterial("ABQ Landmark Accent", Find("Street__FtCement"), new Color(.88f, .70f, .17f));

            // The coordinates match the first verified road slice in RoadNetwork.
            CarWash(new Vector3(101f, 0, -1800f));
            SaulOffice(new Vector3(420f, 0, 320f));
            JesseHouse(new Vector3(-10620f, 0, -3890f));
            LosPollos(new Vector3(-12260f, 0, -11150f));
        }

        static Material Find(string name)
        {
            var renderer = GameObject.Find(name)?.GetComponent<Renderer>();
            return renderer ? renderer.sharedMaterial : null;
        }

        Material MakeMaterial(string name, Material source, Color color)
        {
            var material = source ? new Material(source) : new Material(Shader.Find("HDRP/Lit"));
            material.name = name;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            materials.Add(material);
            return material;
        }

        void CarWash(Vector3 centre)
        {
            var site = Site("A1A Car Wash", centre, new Vector3(48, .04f, 34), pavement);
            Block(site, "A1A building", new Vector3(0, 3.2f, 3), new Vector3(42, 6.4f, 12), wall);
            Block(site, "A1A canopy", new Vector3(0, 5.2f, -11), new Vector3(42, .45f, 7), roof);
            Block(site, "A1A glass front", new Vector3(0, 3.0f, -3.2f), new Vector3(34, 3.0f, .18f), glass);
            Sign(site, "A1A", new Vector3(0, 6.4f, -3.0f), new Color(.86f, .20f, .12f));
            Sign(site, "CAR WASH", new Vector3(0, 5.7f, -3.0f), Color.white, .65f);
        }

        void SaulOffice(Vector3 centre)
        {
            var site = Site("Saul Goodman office", centre, new Vector3(42, .04f, 24), pavement);
            Block(site, "Saul strip mall", new Vector3(0, 3.1f, 2), new Vector3(36, 6.2f, 15), wall);
            Block(site, "Saul awning", new Vector3(0, 5.4f, -6), new Vector3(36, .35f, 3), accent);
            Block(site, "Saul windows", new Vector3(0, 3.0f, -5.55f), new Vector3(27, 2.4f, .16f), glass);
            Sign(site, "LAW", new Vector3(0, 6.1f, -6.2f), new Color(.92f, .75f, .17f));
            Sign(site, "OFFICE", new Vector3(0, 5.45f, -6.2f), Color.white, .6f);
        }

        void JesseHouse(Vector3 centre)
        {
            var site = Site("Jesse Pinkman house", centre, new Vector3(30, .04f, 22), pavement);
            Block(site, "Jesse residence", new Vector3(0, 3.5f, 2), new Vector3(24, 7, 14), wall);
            Block(site, "Jesse roof", new Vector3(0, 7.2f, 2), new Vector3(26, .55f, 16), roof);
            Block(site, "Jesse porch", new Vector3(0, 1.7f, -6.2f), new Vector3(10, .25f, 4), pavement);
            Block(site, "Jesse entry", new Vector3(0, 2.5f, -6.22f), new Vector3(2.2f, 4.5f, .18f), glass);
        }

        void LosPollos(Vector3 centre)
        {
            var site = Site("Los Pollos Hermanos", centre, new Vector3(46, .04f, 34), pavement);
            Block(site, "Los Pollos restaurant", new Vector3(0, 3.2f, 3), new Vector3(38, 6.4f, 18), wall);
            Block(site, "Los Pollos roof", new Vector3(0, 6.6f, 3), new Vector3(40, .5f, 20), roof);
            Block(site, "Los Pollos windows", new Vector3(0, 3.1f, -6.1f), new Vector3(28, 2.8f, .18f), glass);
            Sign(site, "LOS POLLOS", new Vector3(0, 7.3f, -6.4f), new Color(.92f, .78f, .18f), .8f);
            Sign(site, "HERMANOS", new Vector3(0, 6.55f, -6.4f), Color.white, .58f);
        }

        GameObject Site(string name, Vector3 centre, Vector3 size, Material material)
        {
            var site = new GameObject(name + " site");
            site.transform.SetParent(root.transform, false);
            site.transform.localPosition = centre;
            generated.Add(site);
            Block(site, name + " parking", new Vector3(0, -.27f, 0), new Vector3(size.x, .06f, size.z), material);
            return site;
        }

        GameObject Block(GameObject parent, string name, Vector3 local, Vector3 size, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent.transform, false);
            cube.transform.localPosition = local;
            cube.transform.localScale = size;
            if (material) cube.GetComponent<Renderer>().sharedMaterial = material;
            generated.Add(cube);
            return cube;
        }

        void Sign(GameObject site, string text, Vector3 local, Color color, float scale = .9f)
        {
            var sign = new GameObject(site.name + " " + text);
            sign.transform.SetParent(site.transform, false);
            sign.transform.localPosition = local;
            var label = sign.AddComponent<TextMesh>();
            label.text = text;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.characterSize = scale;
            label.fontSize = 64;
            label.color = color;
            generated.Add(sign);
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root);
            foreach (var obj in generated) if (obj) Object.Destroy(obj);
            foreach (var material in materials) if (material) Object.Destroy(material);
            generated.Clear();
            materials.Clear();
        }
    }
}
