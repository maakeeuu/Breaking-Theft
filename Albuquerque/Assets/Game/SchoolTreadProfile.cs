using System;
using UnityEngine;

namespace ABQ
{
    // Attach only to four explicitly measured art families. Primarily for the
    // foot planner: a ray still supplies its untouched contact, height and normal.
    // The marker never creates a floor and is inert on vertical faces/undersides.
    internal sealed class SchoolTreadProfile:MonoBehaviour
    {
        Transform site;
        int family;
        Collider source,flightIdentity;
        internal static void Register(Transform school)
        {
            Collider grand=null,reading=null,arts=null;
            foreach(var c in school.GetComponentsInChildren<Collider>(true))
            {
                string key=c.name;
                int id=key.StartsWith("COL_SG_Grade PLZ | Grand stair | cast bay ",StringComparison.Ordinal)?1:
                    key.StartsWith("COL_SG_Fixed INT.Switchback | flights landings",StringComparison.Ordinal)?2:
                    (key.StartsWith("COL_SG_Fixed ART.Stair",StringComparison.Ordinal) && key.EndsWith("treads and risers",StringComparison.Ordinal) || key.StartsWith("COL_SG_Seam ART.",StringComparison.Ordinal))?3:
                    key.StartsWith("COL_SG_Grade PLZ | Reading terrace | ten risers bay ",StringComparison.Ordinal)?4:0;
                if(id==0)continue;
                var m=c.gameObject.AddComponent<SchoolTreadProfile>();m.site=school;m.family=id;m.source=c;
                // Adjacent bays constitute the same flight for both shoes.
                if(id==1){if(!grand)grand=c;m.flightIdentity=grand;}
                else if(id==4){if(!reading)reading=c;m.flightIdentity=reading;}
                else if(id==3){if(!arts)arts=c;m.flightIdentity=arts;}
                else m.flightIdentity=c;
            }
        }
        internal bool At(Vector3 h,Vector3 normal,out GaitStairInfo info)
        {
            info=default;if(!site || !source || normal.y<.97f)return false;
            var p=site.InverseTransformPoint(h); float l,r,z,sgn,y,rise,depth;int count;
            switch(family)
            {
                case 1:l=-1.4f;r=10;z=7.65f;sgn=-1;y=-.60f;rise=.14f;depth=.4f;count=6;break;
                case 2:
                    bool first=p.x>.20f;
                    l=first?.275f:-1.75f;r=first?2.03f:.06f;
                    z=first?-10.4f:-13.94f;sgn=first?-1:1;y=first?.24f:2.29f;rise=4.10f/24;depth=.295f;count=12;break;
                case 3:
                    bool low=p.x> -27.65f;
                    l=low?-27.55f:-29.08f;r=low?-26.19f:-27.72f;
                    z=low?-9.95f:-13.43f;sgn=low?-1:1;y=low?.285f:2.3865f;rise=4.203f/24;depth=.29f;count=12;break;
                case 4:
                    bool bottom=p.z<22.6f;
                    l=-13.68f;r=-6.1f;z=bottom?20.12f:22.60f;sgn=1;
                    y=bottom?-.6f:.125f;rise=.145f;depth=.35f;count=5;break;
                default:return false;
            }
            float along=(p.z-z)*sgn;
            if(p.x<l || p.x>r || along<-.001f || along>=count*depth)return false;
            int index=Mathf.Clamp(Mathf.FloorToInt(along/depth),0,count-1);
            if(Mathf.Abs(p.y-(y+(index+1)*rise))>.018f)return false;
            info=new GaitStairInfo{Valid=true,Mapped=true,Discrete=true,Index=index,Count=count,Rise=rise,Depth=depth,Run=count*depth,
                Start=site.TransformPoint(new Vector3((l+r)*.5f,y,z)),Uphill=site.TransformDirection(Vector3.forward*sgn),Collider=flightIdentity};
            return true;
        }
    }
}
