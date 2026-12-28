using System;
using System.Collections.Generic;
using System.Linq;
using ABQ;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// School G15 is a fictional set. Only these authored articulations are doors:
// names such as "basket hinge", frame, trim and transom are deliberately not matched.
public static class SchoolDoorBake
{
    readonly struct Spec
    {
        public readonly string id, node;
        public readonly float shutYaw;
        public readonly Vector3 lo, hi;
        public Spec(string id, string node, float yaw,float x,float y,float z,float X,float Y,float Z)
        { this.id=id;this.node=node;shutYaw=yaw;lo=new Vector3(x,y,z);hi=new Vector3(X,Y,Z); }
        public bool Locked=>id=="PREP" || id=="PRINT" || id=="RECORDS";
    }

    // Rest yaws and first slab/extrusion primitive bounds, read from the matching G15 GLB
    // accessors/extras, not from a world AABB that includes the extended lever or jamb.
    static readonly Spec[] Specs={
        new("ENTRY_L", "EXT.Entry.Door.L \u00b7 hinge", 0,-.017f,0,-.124f,1.503f,2.23f,-.046f),
        new("ENTRY_R", "EXT.Entry.Door.R \u00b7 hinge", 0,-1.503f,0,-.124f,.017f,2.23f,-.046f),
        new("GALLERY", "EXT.Gallery / door hinge", 0,-1.136f,-.005f,-.119f,.022f,2.228f,-.045f),
        new("TERRACE", "EXT.Terrace door \u00b7 vertical hinge", 0,-.019f,0,-.107f,1.013f,2.27f,-.049f),
        new("AUDITORIUM_L", "ATH.Auditorium front / leaf 1 hinge", 0,-.019f,0,-.12f,1.5113f,2.289f,-.048f),
        new("AUDITORIUM_R", "ATH.Auditorium front / leaf 2 hinge", 0,-1.5113f,0,-.12f,.019f,2.289f,-.048f),
        new("SCIENCE_LINK","SCI.Classroom link / leaf 1 hinge",0,-.769f,-.001f,.049f,.019f,2.224f,.104f),
        new("SCIENCE_ENTRY_L","SCI.Front vestibule / leaf 1 hinge",0,-1.0113f,0,.048f,.019f,2.289f,.12f),
        new("SCIENCE_ENTRY_R","SCI.Front vestibule / leaf 2 hinge",0,-.019f,0,.048f,1.0113f,2.289f,.12f),
        new("PREP","SCI.Study arch / leaf 1 hinge",0,-.104f,-.001f,-.819f,-.049f,2.194f,.019f),
        new("LAB","INT.Laboratory west wall | glazed timber leaf",90,0,0,.012f,1.254f,2.262f,.056f),
        new("LIBRARY","INT.Library facade | glazed timber leaf",0,0,0,.012f,1.264f,2.262f,.056f),
        new("RECORDS","INT.Office archive | glazed timber leaf",90,0,0,.012f,1.014f,2.262f,.056f),
        new("PRINCIPAL","INT.Principal office | glazed timber leaf",90,0,0,-.056f,1.164f,2.262f,-.012f),
        new("FACULTY_WC","INT.Staff washroom | glazed timber leaf",90,0,0,.012f,1.044f,2.262f,.056f),
        new("FACULTY","INT.Staff workroom front | glazed timber leaf",0,0,0,-.056f,1.184f,2.262f,-.012f),
        new("ART","INT.Art studio south | glazed timber leaf",0,0,0,.012f,1.184f,2.262f,.056f),
        new("MEDIA","INT.Media classroom south | glazed timber leaf",0,0,0,.012f,1.184f,2.262f,.056f),
        new("PRINT","INT.Print workshop north | glazed timber leaf",0,0,0,-.056f,1.184f,2.262f,-.012f),
        new("SEMINAR","INT.Seminar north | glazed timber leaf",0,0,0,-.056f,1.164f,2.262f,-.012f),
    };
    static readonly HashSet<string> Moving=new(Specs.Select(d=>d.node),StringComparer.Ordinal);
    public static bool IsMovingPart(Transform t)
    {
        for(;t;t=t.parent)if(Moving.Contains(t.name) || t.name.StartsWith("SCHOOLDoor_",StringComparison.Ordinal))return true;
        return false;
    }
    // glTF Y-up to this FBX's unconverted, reflected Blender coordinates. The imported
    // SCHOOL origin supplies the final -90 X conversion (its local Z is Unity world up).
    static Vector3 Fbx(Vector3 v)=>new(-v.x,-v.z,v.y);

    public static void Install(GameObject school)
    {
        var all=school.GetComponentsInChildren<Transform>(true);
        if(all.Any(t=>t.name.StartsWith("SCHOOLDoor_",StringComparison.Ordinal)))
            throw new InvalidOperationException("Bake school doors from a clean imported art hierarchy.");
        SchoolDoorDetails.FixSeminarFaceplate(school);
        foreach(var d in Specs)
        {
            var art=all.Single(t=>t.name==d.node);
            var parent=art.parent;
            if(Vector3.Dot(parent.TransformDirection(Vector3.forward),Vector3.up)<.9999f ||
                (parent.lossyScale-Vector3.one).sqrMagnitude>.00001f)
                throw new InvalidOperationException("Unexpected axis/scale on school hinge "+d.id);
            // Preserve all child transforms and the authentic visual hinge pin. Remove
            // only obsolete colliders on the moving hierarchy; never disable a frame.
            foreach(var c in art.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
            foreach(var t in art.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject,0);
            art.localRotation=Quaternion.AngleAxis(-d.shutYaw,Vector3.forward);
            var middle=(d.hi+d.lo)*.5f;
            Vector3 rawAlong=(d.hi.x-d.lo.x>d.hi.z-d.lo.z)?Vector3.right*Mathf.Sign(middle.x):Vector3.forward*Mathf.Sign(middle.z);
            var h=new GameObject("SCHOOLDoor_"+d.id).transform;
            h.SetParent(parent,false);
            h.SetPositionAndRotation(art.position,Quaternion.LookRotation(art.TransformDirection(Fbx(rawAlong)),Vector3.up));
            art.SetParent(h,true);
            Bounds b=default;
            for(int i=0;i<8;i++){
                var v=new Vector3((i&1)==0?d.lo.x:d.hi.x,(i&2)==0?d.lo.y:d.hi.y,(i&4)==0?d.lo.z:d.hi.z);
                var p=h.InverseTransformPoint(art.TransformPoint(Fbx(v)));
                if(i==0)b=new Bounds(p,Vector3.zero);else b.Encapsulate(p);
            }
            if(b.size.z<.74f || b.size.z>1.55f || b.size.x<.04f || b.size.x>.095f ||
                    b.size.y<2.1f || b.size.y>2.31f || b.min.z<-.03f || b.min.z>.01f)
                throw new InvalidOperationException("School slab bounds failed for "+d.node+": "+b);
            if(!d.Locked)
            {
                // A centred double-action spindle replaces the offset one-way hinge.
                // Keep all original coloured, glazed and handle surfaces intact.
                float trimH=d.id is "TERRACE" or "SCIENCE_LINK" ? 0f:.015f;
                float advance=d.id is "TERRACE" or "GALLERY" or "AUDITORIUM_L" or "AUDITORIUM_R"
                    or "SCIENCE_ENTRY_L" or "SCIENCE_ENTRY_R" ? .060f : d.id=="SCIENCE_LINK" ? .045f : .044f;
                float trimTop=d.node.StartsWith("INT.",StringComparison.Ordinal) ? .010f : .004f;
                const float trimBottom=.004f;
                var scale=new Vector3(1,(b.size.y-trimTop-trimBottom)/b.size.y,(b.size.z-trimH)/b.size.z);
                var translate=new Vector3(0,b.min.y*(1-scale.y)+trimBottom,b.min.z*(1-scale.z)+trimH);
                var spindle=new Vector3(b.center.x,0,advance);
                var carrier=new GameObject("Double-action leaf artwork").transform;carrier.SetParent(h,false);
                art.SetParent(carrier,true);
                h.position+=h.TransformVector(spindle);
                carrier.localScale=scale;carrier.localPosition=translate-spindle;
                var min=Vector3.Scale(b.min,scale)+translate-spindle;
                var max=Vector3.Scale(b.max,scale)+translate-spindle;
                b.SetMinMax(min,max);
                // Compact the deeply protruding original front-portal pull bars
                // towards their correct panel surface. With a central spindle
                // a full-depth one-way push bar would scrape the jamb at 70–90°.
                if(d.id.StartsWith("ENTRY_",StringComparison.Ordinal)){
                    var hardware=art.GetComponentsInChildren<MeshFilter>(true).Single(x=>x.name.EndsWith("hardware",StringComparison.Ordinal)).transform;
                    var grip=new GameObject("Compact double-action portal hardware").transform;
                    grip.SetParent(h,false);hardware.SetParent(grip,true);
                    grip.localScale=new Vector3(.55f,1,1);
                    SchoolDoorDetails.FitPortalBar(h,hardware.GetComponent<MeshFilter>(),d.id);
                }
            }
            var box=h.gameObject.AddComponent<BoxCollider>();box.center=b.center;box.size=b.size;
            box.contactOffset=.004f;
            if(!d.Locked){
                // Game's existing Walk.Passage ticks and syncs these hinges before capsule
                // movement and selects physical latch targets for the same hand animation.
                var swing=h.gameObject.AddComponent<SaulOfficeDoor>();
                var gate=h.gameObject.AddComponent<SchoolDoorHinge>();
                float envelope=b.extents.x;
                swing.Configure("SCHOOL_"+d.id,Vector3.forward,b.max.z,envelope,82f);
            }
        }
        Debug.Log("SCHOOL DOORS: 20 closed authored leaves, 17 contact hinges, 3 fixed non-public leaves; no proximity triggers.");
    }
}





