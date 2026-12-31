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
        internal Transform Root => root.transform;
        internal readonly FuelStations Stations;
        internal readonly Outfitters Clothes;
        internal readonly List<VendingMachine> VendingMachines=new();
        readonly List<GameObject> generated = new();
        readonly List<Material> materials = new();
        readonly Material wall, roof, glass, asphalt, pavement, accent;

        internal static readonly Vector3 CarWashCentre = new(118.1f, 0, -1772.9f);
        internal static readonly Vector3 SaulOfficeCentre = new(420f, 0, 344f);
        // School frontage sits beside the verified east/west road slice at Z=320.
        // The imported school prefab keeps its authored interior and entrance anchors.
        // Imported front asphalt Y=-.695; its local +35 m end butts the existing road shoulder at Z=314.9.
        internal static readonly Vector3 SchoolCentre = new(560f, .652f, 279.9f);
        Mesh schoolVerge;
        // North of Z=-11150, facade facing south across the parking lot.
        // 34 m lot: its near edge meets the road's 5.1 m asphalt shoulder.
        internal static readonly Vector3 LosPollosCentre = new(-12260f, 0, -11127.9f);
        const float LosPollosWidth = 46f;
        const float LosPollosDepth = 34f;
        const float LosPollosRear = 27.8f; // Rear service and drive-thru pavement; frontage remains fixed.
        // Just above the desert (-.05) and level with the asphalt shoulder.
        const float ParkingTop = -.043f;
        const float ParkingThickness = .06f;

        internal static bool LosPollosParking(Vector3 point) =>
            Within(point, LosPollosCentre, -LosPollosWidth * .5f, LosPollosWidth * .5f,
                -LosPollosDepth * .5f, LosPollosRear);

        internal static bool CarWashLot(Vector3 point) =>
            Within(point, CarWashCentre, -38f, 38f, -19f, 19f);

        internal static bool SchoolLot(Vector3 point) =>
            SchoolGround.OnLot(point);

        // These are the existing landmark pavement bounds, not building
        // trigger volumes. Shared with the surface/dust classification.
        internal static bool IsPavedLandmark(Vector3 point) =>
            Within(point,BloodCargoProps.Shop,-39,39,-32,32) ||
            FuelStations.OnLot(point) ||
            Outfitters.OnLot(point) ||
            LosPollosParking(point) ||
            CarWashLot(point) ||
            SchoolLot(point) ||
            Within(point, SaulOfficeCentre, -20.9f, 20.9f, -18.9f, 11.8f);

        static bool Within(Vector3 point, Vector3 centre, float minX, float maxX, float minZ, float maxZ)
            => point.x >= centre.x + minX && point.x <= centre.x + maxX &&
               point.z >= centre.z + minZ && point.z <= centre.z + maxZ;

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
            CarWash(CarWashCentre);
            // The existing frontage runs east/west at Z=320; the apron meets its north shoulder.
            SaulOffice(SaulOfficeCentre);
            // Jesse's original south parcel; the entrance faces its existing frontage road.
            JesseHouse(JesseHouseSite.Centre);
            LosPollos(LosPollosCentre);
            School(SchoolCentre);
            Stations=new FuelStations(root.transform);
            Clothes=new Outfitters(root.transform);
            VendingMachines.AddRange(Stations.DrinkMachines);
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
            // Existing Lobby_SodaVend is on the west wall, facing east.
            // Match its narrower fascia; do not move or duplicate its cabinet.
            VendingMachines.Add(new VendingMachine(site.transform,new Vector3(-22.974f,.064f,-.90f),-90f,.78f));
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

        void School(Vector3 centre)
        {
            var asset = Resources.Load<GameObject>("Landmarks/WalterSchool");
            if (!asset)
            {
                Debug.LogError("Missing Walter White school prefab. Rebuild it with ABQ/Landmarks/Bake Walter White school.");
                return;
            }
            var site = Object.Instantiate(asset, root.transform, false);
            site.name = "Walter White school site";
            site.transform.localPosition = centre;
            SchoolGround.Register(site.transform);
            schoolVerge=SchoolGround.AddVerge(site.transform,Resources.Load<Material>("Horizon/Arroyo"));
        }

        void LosPollos(Vector3 centre)
        {
            PollosSite.Install(root.transform,centre);
        }

        GameObject Site(string name, Vector3 centre, Vector3 size, Material material)
        {
            var site = new GameObject(name + " site");
            site.transform.SetParent(root.transform, false);
            site.transform.localPosition = centre;
            generated.Add(site);
            Block(site, name + " parking", new Vector3(0, ParkingTop - ParkingThickness * .5f, 0), new Vector3(size.x, ParkingThickness, size.z), material);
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
            SchoolGround.Clear();
            if (schoolVerge) Object.Destroy(schoolVerge);
            if (root) Object.Destroy(root);
            foreach (var obj in generated) if (obj) Object.Destroy(obj);
            foreach (var material in materials) if (material) Object.Destroy(material);
            generated.Clear();
            materials.Clear();
        }
    }
}
