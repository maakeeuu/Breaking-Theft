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

            WalterExterior();
            // The coordinates match the first verified road slice in RoadNetwork.
            // A1A lot meets the east edge of the X=75 access road and north edge of Z=-1800.
            CarWash(new Vector3(118.1f, 0, -1772.9f));
            // The existing frontage runs east/west at Z=320; the apron meets its north shoulder.
            SaulOffice(new Vector3(420f, 0, 344f));
            // Jesse's original south parcel; the entrance faces its existing frontage road.
            JesseHouse(JesseHouseSite.Centre);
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

        void WalterExterior()
        {
            var asset=Resources.Load<GameObject>("Landmarks/WalterExterior");
            if(!asset){Debug.LogError("Missing Walter exterior prefab; bake it with ABQ/Landmarks/Bake Walter exterior.");return;}
            var site=Object.Instantiate(asset,root.transform,false);site.name="Walter White exterior site";
        }

        void CarWash(Vector3 centre)
        {
            var asset = Resources.Load<GameObject>("Landmarks/A1ACarWash");
            if (!asset)
            {
                Debug.LogError("Missing A1A car wash landmark prefab. Rebuild it with ABQ/Landmarks/Bake A1A car wash.");
                return;
            }
            var site = Object.Instantiate(asset, root.transform, false);
            site.name = "A1A Car Wash site";
            site.transform.localPosition = centre;
        }

        void SaulOffice(Vector3 centre)
        {
            var asset = Resources.Load<GameObject>("Landmarks/SaulOffice");
            if (!asset)
            {
                Debug.LogError("Missing SaulOffice landmark prefab. Rebuild it with ABQ/Landmarks/Bake Saul office.");
                return;
            }
            var site = Object.Instantiate(asset, root.transform, false);
            site.name = "Saul Goodman office site";
            site.transform.localPosition = centre;
        }

        void JesseHouse(Vector3 centre)
        {
            var asset = Resources.Load<GameObject>("Landmarks/JesseHouse");
            if (!asset)
            {
                Debug.LogError("Missing Jesse house landmark prefab. Rebuild it with ABQ/Landmarks/Bake Jesse house.");
                return;
            }
            var site = Object.Instantiate(asset, root.transform, false);
            site.name = "Jesse Pinkman house site";
            site.transform.SetLocalPositionAndRotation(centre,JesseHouseSite.Facing);
            JesseTreadSupport.Install(site.transform);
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
