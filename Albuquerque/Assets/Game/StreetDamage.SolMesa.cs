using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    internal sealed partial class StreetDamage
    {
        // The FBX groups unrelated pieces by paint. Blender splits off the
        // moving parts, retaining its original UVs, bevels and corner normals.
        static readonly string[] StationGroups={
            "SM_Islands_Amber","SM_Islands_Steel","SM_Islands_Dark","SM_Islands_Teal",
            "SM_Market_Poster","SM_Market_Teal","SM_Market_Glass"
        };
        static readonly float[] Mullions={-2.268f,-.766f,.766f,2.268f};
        readonly List<Transform> markets=new(4);

        void InstallStations(Transform landmarks)
        {
            foreach(Transform station in landmarks)
            {
                if(station.name!="Sol Mesa")continue;
                var source=new Dictionary<string,Material>();
                foreach(string name in StationGroups)
                {
                    var renderer=station.Find(name)?.GetComponent<MeshRenderer>();
                    if(!renderer || !renderer.sharedMaterial)
                    {
                        Debug.LogError("Sol Mesa missing station surface "+name);
                        return;
                    }
                    source.Add(name,renderer.sharedMaterial);
                }
                var old=new List<BoxCollider>();
                foreach(Transform child in station)
                    if((child.name is "Fuel island" or "Canopy post" or "Storefront" or "Dispenser") &&
                       child.TryGetComponent(out BoxCollider box))old.Add(box);
                if(old.Count!=12)
                {
                    Debug.LogError("Sol Mesa contact layout changed. Recheck SolMesaImporter.");
                    return;
                }
                if(!kit.ContainsKey("smBollard"))
                {
                    var asset=Resources.Load<TextAsset>("ABQ/SolMesaDamage");
                    if(!asset)throw new FileNotFoundException("Missing Sol Mesa island kit.");
                    using var data=new MemoryStream(asset.bytes,false);
                    Resources.UnloadAsset(asset);
                    using var gzip=new GZipStream(data,CompressionMode.Decompress);
                    using var reader=new BinaryReader(gzip);
                    if(reader.ReadInt32()!=0x31304D53)throw new InvalidDataException("Sol Mesa island kit version");
                    ReadModels(reader,source);
                }
                ReplaceStationGroups(station,source["SM_Market_Glass"]);
                foreach(string name in StationGroups)station.Find(name).GetComponent<MeshRenderer>().enabled=false;
                foreach(var collider in old)collider.enabled=false;
                markets.Add(station);
            }
        }

        void ReplaceStationGroups(Transform station,Material glass)
        {
            var root=Node("Sol Mesa fixtures",station);
            var frame=Node("Framing",root);
            var stops=Node("Framing impacts",root);
            stops.gameObject.layer=Revolver.TargetLayer;
            foreach(string fixedPart in new[]{"smApronStripe","smMachinePrints","smMarketTrim"})
                Visual(fixedPart,Node(fixedPart,root));

            void Fixed(Vector3 centre,Vector3 size)
            {
                var contact=frame.gameObject.AddComponent<BoxCollider>();
                contact.center=centre;contact.size=size;
                var shot=stops.gameObject.AddComponent<BoxCollider>();
                shot.center=centre;shot.size=size;shot.excludeLayers=~0;
            }
            void LoosePart(string model,float x,float z)
            {
                var pivot=Node(model,root);
                pivot.localPosition=new Vector3(x,.139f,z);
                Visual(model,pivot);
                var bounds=kit[model].mesh.bounds;
                Hull(new Item(model,pivot),bounds.center,bounds.size);
            }
            void Panel(float x,float low,float high,float width,float depth,string transfer=null)
            {
                var anchor=Node("Market pane",root);
                anchor.localPosition=new Vector3(x,(high+low)*.5f,depth);
                var sheet=Node("Safety glass",anchor);
                sheet.localScale=new Vector3(width,high-low,1);
                var item=new Item("pane",anchor){pane=Visual("pane",sheet),size=new Vector3(width,high-low,.042f)};
                item.pane.sharedMaterial=glass;
                item.pane.shadowCastingMode=ShadowCastingMode.Off;
                Hull(item,Vector3.zero,item.size);
                if(transfer==null)return;
                var print=Node(transfer,anchor);
                // Graphics adhere to their own panes. Vending wraps stay
                // attached to the machines even when both windows are gone.
                bool tint=transfer=="smTint";
                print.localPosition=new Vector3(0,(tint?2.875f:1.88f)-anchor.localPosition.y,tint?-.021f:-.014f);
                Visual(transfer,print);
            }

            // Replace the former 1.15 m solid island with the measured curb,
            // pump bodies, canopy columns and independently moving hardware.
            for(int side=-1;side<=1;side+=2)
            {
                float pump=side*4;
                Fixed(new Vector3(pump,.071f,-4),new Vector3(1.6f,.136f,9.4f));
                for(int end=-1;end<=1;end+=2)
                {
                    Fixed(new Vector3(pump,2.27f,-4+end*1.51f),new Vector3(.53f,4.26f,.58f));
                    Fixed(new Vector3(pump,1.32f,-4+end*2.8f),new Vector3(.96f,2.36f,1.36f));
                    Fixed(new Vector3(pump+end*.5f,1.56f,-4),new Vector3(.068f,2.86f,.068f));
                    LoosePart("smBollard",pump-.491f,-4+end*4.035f);
                    LoosePart("smBollard",pump+.491f,-4+end*4.035f);
                    LoosePart("smCan",pump,-4+end*.6f);
                }
                Fixed(new Vector3(pump,2.3f,-4),new Vector3(1.163f,1.69f,.426f));

                // Keep masonry, sill, mullions and header solid when a panel
                // shatters. The sliding door leaves retain their own contacts.
                Fixed(new Vector3(6.625f*side,.462f,7.36f),new Vector3(10.68f,.721f,.37f));
                Fixed(new Vector3(1.25f*side,1.457f,7.26f),new Vector3(.093f,2.716f,.162f));
                foreach(float column in new[]{1.525f,6.65f,11.757f})
                    Fixed(new Vector3(side*column,2.06f,7.257f),new Vector3(.53f,4.02f,.548f));
                foreach(float span in new[]{4.085f,9.195f})
                {
                    float bay=span*side;
                    foreach(float offset in Mullions)
                        Fixed(new Vector3(bay+offset,2.015f,7.218f),new Vector3(.082f,2.405f,.141f));
                    foreach(float rail in new[]{.867f,2.634f,3.142f})
                        Fixed(new Vector3(bay,rail,7.214f),new Vector3(4.615f,.093f,.138f));
                    for(int i=1;i<Mullions.Length;i++)
                    {
                        float x=bay+(Mullions[i-1]+Mullions[i])*.5f;
                        float width=Mullions[i]-Mullions[i-1]-.08f;
                        Panel(x,.912f,2.589f,width,7.28f,span>8 && i==2?"smWindowPrint":null);
                        Panel(x,2.679f,3.097f,width,7.28f,"smTint");
                    }
                }
            }
            Fixed(new Vector3(0,3.863f,7.35f),new Vector3(24,1.387f,.365f));
            Fixed(new Vector3(0,2.747f,7.255f),new Vector3(2.705f,.136f,.196f));
            Panel(0,2.813f,3.177f,2.41f,7.27f);
        }

        void VerifyStations(Action<bool,string> check)
        {
            check(markets.Count==FuelStations.SiteCount,"station damage installed on every forecourt");
            foreach(var station in markets)
            {
                var fixtures=station.Find("Sol Mesa fixtures");
                int glass=0,posts=0,cans=0;
                foreach(Transform part in fixtures)
                {
                    if(part.name=="Market pane")glass++;
                    if(part.name=="smBollard")posts++;
                    if(part.name=="smCan")cans++;
                }
                check(glass==25 && posts==8 && cans==4,"station hardware "+station.position);
                bool Trace(Vector3 from,int layer,out RaycastHit hit)=>
                    Physics.Raycast(station.TransformPoint(from),station.forward,out hit,.8f,1<<layer,QueryTriggerInteraction.Ignore);
                var window=new Vector3(9.195f,1.88f,6.9f);
                if(!Trace(window,Revolver.TargetLayer,out var ray) || !Target(ray.collider,out var pane))
                {
                    check(false,"station poster contact "+station.position);
                    continue;
                }
                var print=pane.site.Find("smWindowPrint");
                check(print && print.gameObject.activeInHierarchy && Hand(ray.collider,ray.point,station.forward,true,false) &&
                    !print.gameObject.activeInHierarchy && !Trace(window,0,out _) && !Trace(window,Revolver.TargetLayer,out _),
                    "station poster and both contact layers leave with the pane");
                check(Trace(window+Vector3.left*1.517f,0,out _) && Trace(window+Vector3.up,0,out _) &&
                    Trace(window+Vector3.left*.766f,0,out _),"adjacent panel, transom and mullion survive");
                // Each sliding leaf stops one millimetre short of x=0.
                foreach(int side in new[]{-1,1})
                    check(Trace(new Vector3(side*.626f,1.4f,7.1f),0,out var leaf) &&
                        leaf.collider.name==(side<0?"SlideL":"SlideR"),"sliding leaf survives "+side);
                check(fixtures.Find("smMachinePrints").gameObject.activeInHierarchy,"vending graphics survive");
                var mount=new Vector3(3.509f,.71f,-8.5f);
                if(Trace(mount,0,out var impact) && Target(impact.collider,out var pole))
                {
                    Bike(impact.collider,impact.point,-station.forward,station.forward*16f);
                    check(pole.kind=="smBollard" && pole.broken && pole.pieces.Count==1 &&
                        !Trace(mount,0,out _) && Trace(mount+Vector3.right*.982f,0,out _),
                        "bike shears one bollard and keeps its neighbouring post");
                }
                else check(false,"island bollard contact");
                check(Physics.Raycast(station.TransformPoint(3.1f,.72f,-4.6f),station.right,out var tap,1,
                      1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore) && Target(tap.collider,out var bin) &&
                      bin.kind=="smCan" && Hand(tap.collider,tap.point,station.right,false,true) &&
                      bin.broken && bin.pieces.Count==1,"island container responds to melee");
            }
        }
    }
}
