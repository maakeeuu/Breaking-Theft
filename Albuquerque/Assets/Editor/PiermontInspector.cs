using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

// Read-only survey overlay. Does not add GameObjects, reimport assets or dirty the scene.
public sealed class PiermontInspector : EditorWindow
{
    [MenuItem("ABQ/Geography/District inspector")]
    static void Open() => GetWindow<PiermontInspector>("District GIS");

    [Flags]
    enum Layers { Boundary=1, Cells=2, Roads=4, Buildings=8, Sidewalks=16, Parcels=32, Labels=64, Junctions=128 }
    [SerializeField] Layers layers=Layers.Boundary|Layers.Cells|Layers.Roads|Layers.Buildings|Layers.Junctions;
    [SerializeField] bool visible=true;
    [SerializeField] string folder, selected;
    readonly List<(Layers layer,Color color,Vector3[] points)> strokes=new();
    readonly Dictionary<string,JToken> buildings=new();
    readonly Dictionary<string,JToken> baked=new();
    readonly Dictionary<Vector2Int,JToken> cells=new();
    readonly List<(string id,Vector3 at)> labels=new();
    readonly List<string> errors=new();
    string district, summary;
    double east,north;
    float cellSize;
    Vector3 centre,up;
    float size;
    int parcelCount;
    Vector2 scroll;

    void OnEnable()
    {
        if(string.IsNullOrEmpty(folder))
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../SourceArt/Albuquerque/District"));
        Reload();
        SceneView.duringSceneGui+=Overlay;
        EditorApplication.playModeStateChanged+=Mode;
    }

    void OnDisable()
    {
        SceneView.duringSceneGui-=Overlay;
        EditorApplication.playModeStateChanged-=Mode;
        SceneView.RepaintAll();
    }

    void Mode(PlayModeStateChange _) => Repaint();
    JToken Read(string name) => JToken.Parse(File.ReadAllText(Path.Combine(folder,name+".json")));
    static Vector3 Point(JToken p) => new((float)p[0],0,(float)p[1]);
    static Vector2Int Key(JToken p) => new((int)p[0],(int)p[1]);
    static Vector3[] PathOf(JToken line) => line.Select(Point).ToArray();
    static Vector3[] Rectangle(float x,float z,float w,float h) => new[]
    {
        new Vector3(x,0,z),new Vector3(x+w,0,z),new Vector3(x+w,0,z+h),
        new Vector3(x,0,z+h),new Vector3(x,0,z)
    };

    void Reload()
    {
        strokes.Clear(); labels.Clear(); buildings.Clear(); baked.Clear(); cells.Clear(); errors.Clear();
        summary=null; parcelCount=0;
        try
        {
            var cfg=Read("DistrictDefinition");
            district=(string)cfg["id"];
            east=(double)cfg["origin"][0]; north=(double)cfg["origin"][1];
            up=Point(cfg["trueNorthXZ"]).normalized;
            Vector3 a=Point(cfg["bounds"]), b=new((float)cfg["bounds"][2],0,(float)cfg["bounds"][3]);
            centre=(a+b)*.5f;
            size=Vector3.Distance(a,b)*.54f;
            if((float)cfg["scale"]!=1 || (string)cfg["axis"]!="X=-grid north, Z=grid east" ||
               (int)cfg["crs"]!=32613 || b.x<=a.x || b.z<=a.z || up.sqrMagnitude<.99f)
                throw new InvalidDataException("Expected metre grid, EPSG:32613, X south, Z east.");
            strokes.Add((Layers.Boundary,Color.yellow,Rectangle(a.x,a.z,b.x-a.x,b.z-a.z)));
            var world=Read("WorldCells");
            cellSize=(float)world["size"];
            if(cellSize<=0) throw new InvalidDataException("Invalid cell size");
            foreach(var cell in world["cells"])
            {
                var k=Key(cell["cell"]);
                if(!cells.TryAdd(k,cell["triangles"])) errors.Add("Duplicate cell "+k);
                strokes.Add((Layers.Cells,new Color(.50f,.67f,1f,.45f),
                    Rectangle(k.x*cellSize,k.y*cellSize,cellSize,cellSize)));
            }
            foreach(var record in world["buildings"])
            {
                string id=(string)record["id"];
                if(!baked.TryAdd(id,record)) errors.Add("Duplicate baked building "+id);
            }
            foreach(var item in Read("BuildingRegistry"))
            {
                string id=(string)item["id"];
                if(!buildings.TryAdd(id,item)) errors.Add("Duplicate footprint "+id);
                var ring=PathOf(item["outline"]);
                if(ring.Length<4 || ring[0]!=ring[ring.Length-1]) errors.Add("Open outline "+id);
                var at=Point(item["at"]);
                labels.Add((id,at));
                var key=Vector2Int.FloorToInt(new Vector2(at.x,at.z)/cellSize);
                bool ok=baked.TryGetValue(id,out var model) && Key(model["cell"])==key &&
                        cells.ContainsKey(key) && Vector3.Distance(at,Point(model["at"]))<.002f &&
                        (string)item["profile"]==(string)model["profile"];
                if(!ok) errors.Add("Missing or stale cell/profile "+id);
                var color=!ok ? Color.red : (string)item["confidence"]=="Unverified" ? Color.magenta : Color.cyan;
                strokes.Add((Layers.Buildings,color,ring));
            }
            foreach(string id in baked.Keys.Except(buildings.Keys)) errors.Add("Extra baked building "+id);
            var roads=new HashSet<string>();
            foreach(var r in Read("Roads"))
            {
                var road=PathOf(r["line"]);
                string id=(string)r["id"];
                float radius=(float)r["width"]*.5f;
                if(!roads.Add(id) || road.Length<2 || radius<=0)
                { errors.Add("Duplicate or invalid road "+id); continue; }
                strokes.Add((Layers.Roads,Color.white,road));
                // Nominal widths only. Junction fillets and driveway cuts are authored by bake.py.
                for(int i=1;i<road.Length;i++)
                {
                    var side=Vector3.Cross(Vector3.up,road[i]-road[i-1]).normalized*radius;
                    strokes.Add((Layers.Roads,Color.gray,new[]{road[i-1]+side,road[i]+side}));
                    strokes.Add((Layers.Roads,Color.gray,new[]{road[i-1]-side,road[i]-side}));
                }
                labels.Add(($"{r["name"]} {id} · {radius*2:F1} m",road[road.Length/2]));
            }
            foreach(var j in Read("Junctions"))
            {
                var pos=Point(j["at"]);
                strokes.Add((Layers.Junctions,Color.green,Rectangle(pos.x-.6f,pos.z-.6f,1.2f,1.2f)));
            }
            foreach(var feature in Read("InfrastructureRegistry"))
                if((string)feature["type"]=="sidewalk" && feature["line"]!=null)
                    strokes.Add((Layers.Sidewalks,new Color(1,.6f,.2f),PathOf(feature["line"])));
            string packet=Path.Combine(Application.dataPath,"World",district,"Resources",district+".bytes");
            if(!File.Exists(packet)) errors.Add("Missing "+district+".bytes");
            else CheckPackets(packet);
            summary=$"{district} · {cfg["epoch"]} · EPSG:32613\n{buildings.Count} footprints · {roads.Count} roads · {cells.Count} cells";
            if(!buildings.ContainsKey(selected??"")) selected=buildings.Keys.FirstOrDefault();

            // External validation layer only. Never copy or include its coordinates in exports.
            string parcels=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../geo-sources/parcel-check.json"));
            if(district=="Piermont" && File.Exists(parcels))
                foreach(var lot in JObject.Parse(File.ReadAllText(parcels)).Properties())
                {
                    strokes.Add((Layers.Parcels,new Color(.7f,.95f,.38f,.65f),PathOf(lot.Value)));
                    parcelCount++;
                }
        }
        catch(Exception ex) { errors.Add(ex.Message); }
        SceneView.RepaintAll();
    }

    void CheckPackets(string path)
    {
        using var r=new BinaryReader(File.OpenRead(path));
        if(r.ReadUInt32()!=0x31514241) { errors.Add("Expected ABQ1 header"); return; }
        int extent=r.ReadInt32(),count=r.ReadInt32();
        if(count!=cells.Count || extent<=0) { errors.Add("Stale packet header"); return; }
        long side=extent*4L+1;
        r.BaseStream.Position+=checked(5*side*side); // Float grade + byte surface mask.
        var seen=new HashSet<Vector2Int>();
        for(int i=0;i<count;i++)
        {
            var k=new Vector2Int(r.ReadInt32(),r.ReadInt32());
            if(!seen.Add(k) || !cells.ContainsKey(k)) errors.Add("Unknown or duplicate packet "+k);
            for(int j=0;j<6;j++)
            {
                int n=r.ReadInt32();
                if(n<2 || r.BaseStream.Position+n>r.BaseStream.Length || r.ReadUInt16()!=0x8b1f)
                    throw new InvalidDataException($"Missing or invalid gzip packet {k} / {j}");
                r.BaseStream.Position+=n-2;
            }
        }
        if(r.BaseStream.Position!=r.BaseStream.Length) errors.Add("Extra bytes after final cell");
    }

    void Frame(Vector3 position,float span)
    {
        var view=SceneView.lastActiveSceneView;
        if(view) view.LookAt(position,Quaternion.LookRotation(Vector3.down,up),span,true,true);
    }

    void OnGUI()
    {
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("District folder",EditorStyles.boldLabel);
        EditorGUILayout.LabelField(folder,EditorStyles.wordWrappedMiniLabel);
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Open district…"))
            {
                string next=EditorUtility.OpenFolderPanel("Normalized district",folder,"");
                if(!string.IsNullOrEmpty(next)) { folder=next; Reload(); }
            }
            if(GUILayout.Button("Reload + validate")) Reload();
        }
        if(summary!=null)
        {
            EditorGUILayout.HelpBox(summary+$" · {parcelCount} external parcels",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            visible=EditorGUILayout.Toggle("Scene overlay",visible);
            layers=(Layers)EditorGUILayout.EnumFlagsField("Plan layers",layers);
            if(EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            if(GUILayout.Button("Plan · true north up")) Frame(centre,size);
            EditorGUILayout.LabelField("Plan at Y=0 · grey = nominal road edges · orange = mapped sidewalks · magenta = unverified · Shift-click nearest building",EditorStyles.wordWrappedMiniLabel);
            selected=EditorGUILayout.TextField("OSM way",selected??"");
            if(buildings.TryGetValue(selected,out var item))
            {
                Vector3 p=Point(item["at"]);
                var geo=item["lonLat"];
                EditorGUILayout.LabelField($"{item["profile"]} · {item["source"]} {item["date"]} · {item["confidence"]}\n"+
                    $"X {p.x:F3}  Z {p.z:F3} m · E {east+p.z:F3}  N {north-p.x:F3}\n"+
                    $"WGS84  {(double)geo[1]:F7}, {(double)geo[0]:F7}\n"+
                    $"Ground NAVD88 {item["roof"]?["ground"]?.ToString()??"?"} m · {item["appearance"]} · {item["reference"]}",
                    EditorStyles.wordWrappedLabel);
                if(GUILayout.Button("Frame building")) Frame(p,26);
                if(baked.TryGetValue(selected,out var model)) ShowCell(model);
            }
            if(errors.Count==0) EditorGUILayout.HelpBox("Index and packet headers consistent. Geometry and physics require separate checks.",MessageType.Info);
        }
        foreach(string err in errors) EditorGUILayout.HelpBox(err,MessageType.Warning);
        if(GUILayout.Button("Copy validation summary")) EditorGUIUtility.systemCopyBuffer=summary+"\nIssues: "+errors.Count+"\n"+string.Join("\n",errors);
        EditorGUILayout.EndScrollView();
    }

    void ShowCell(JToken model)
    {
        var k=Key(model["cell"]);
        if(!cells.TryGetValue(k,out var t)) return;
        string roof=model["height"]!=null ? $"height {model["height"]} m" : "existing structure";
        EditorGUILayout.LabelField($"Cell {k} · {roof}\nTriangles  solid {t["solid"]} · far {t["far"]} · mid {t["mid"]} · near {t["near"]}",EditorStyles.wordWrappedLabel);
        if(!Application.isPlaying) return;
        // Inspect only the selected cell. Band renderers are swapped by PiermontDistrict.
        var root=GameObject.Find(district);
        if(!root) { EditorGUILayout.LabelField("District not loaded"); return; }
        string prefix=$"{district} {k.x},{k.y} / ";
        string lod="none";
        bool ground=false, solid=false;
        foreach(Transform child in root.transform)
        {
            if(!child.gameObject.activeInHierarchy || !child.name.StartsWith(prefix,StringComparison.Ordinal)) continue;
            if(!int.TryParse(child.name.Substring(prefix.Length),out int band)) continue;
            if(band<2 && child.TryGetComponent<MeshCollider>(out var c) && c.enabled && c.sharedMesh)
            { if(band==0) ground=true; else solid=true; }
            if(band>=3 && child.TryGetComponent<MeshRenderer>(out var r) && r.enabled)
                lod=band==3?"far":band==4?"mid":"near";
        }
        EditorGUILayout.LabelField($"Active band {lod} · colliders  terrain {ground} / solid {solid}",EditorStyles.wordWrappedLabel);
    }

    void OnInspectorUpdate() { if(visible && Application.isPlaying) Repaint(); }

    void Overlay(SceneView view)
    {
        if(!visible || summary==null) return;
        var e=Event.current;
        if(e.type==EventType.MouseDown && e.shift && !e.alt && e.button==0)
        {
            var ray=HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if(!new Plane(Vector3.up,0).Raycast(ray,out var distance)) return;
            var p=ray.GetPoint(distance);
            float nearest=35*35;
            string id=null;
            foreach(var b in buildings)
            {
                float d=(Point(b.Value["at"])-p).sqrMagnitude;
                if(d<nearest) { nearest=d; id=b.Key; }
            }
            if(id!=null) { selected=id; e.Use(); Repaint(); view.Repaint(); }
        }
        if(e.type!=EventType.Repaint) return;
        using(new Handles.DrawingScope(Color.white))
        {
            foreach(var s in strokes)
                if((layers&s.layer)!=0) { Handles.color=s.color; Handles.DrawPolyLine(s.points); }
            Handles.color=Color.white;
            if((layers&Layers.Labels)!=0 && view.size<150)
                foreach(var entry in labels)
                    if((entry.at-view.pivot).sqrMagnitude<view.size*view.size)
                        Handles.Label(entry.at,entry.id);
            if(buildings.TryGetValue(selected??"",out var b))
            {
                var position=Point(b["at"]);
                Handles.color=Color.yellow;
                Handles.DrawWireDisc(position,Vector3.up,2);
                Handles.Label(position,selected+" · "+b["profile"]);
            }
        }
    }
}
