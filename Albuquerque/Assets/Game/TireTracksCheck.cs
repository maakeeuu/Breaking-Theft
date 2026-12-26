#if UNITY_EDITOR
using System;
using UnityEngine;

namespace ABQ
{
    internal sealed partial class TireTracks
    {
        internal void CheckStrips()
        {
            static void Expect(bool value,string label)
            {
                if(!value)throw new InvalidOperationException("Tire tracks: "+label);
            }

            Expect(rubber && !UnityEditor.ShaderUtil.ShaderHasError(rubber.shader),"missing or invalid shader");
            void At(float x,float z=-22.7f,float y=-.045f,float load=.85f)
                =>Sample(2,new Vector3(x,y,z),load,2f,1f);
            At(80);At(80.4f);At(80.8f,-22.6f);
            Expect(count==2 && positions[2]==positions[4] && positions[3]==positions[5],"joined edges");
            Expect(Mathf.Abs((positions[3]-positions[2]).magnitude-2*halfWidth)<.001f,"tread width");
            At(81,load:0);
            Expect(count==3 && !tires[2].active && detail[11].z==0,"taper on release");
            At(81.4f);At(98);
            Expect(count==3,"teleport gap");
            At(98.4f,y:1.55f);
            Expect(!tires[2].active,"unsupported contact");
            At(200,-44);At(201,-44);
            Expect(count==3 && !tires[2].active,"sand");
            At(100);
            Advance(null,0,0,false,0,.016f);
            At(100.4f);
            Expect(count==3 && tires[2].length==0,"separated airborne stroke");

            float ramp=Street.LaunchStart+11;
            for(int i=0;i<2;i++)
            {
                var point=new Vector3(ramp+i*.5f,0,Street.LaunchZ);
                At(point.x,point.z,Street.Height(point));
            }
            Expect(count==4 && Mathf.Abs(positions[14].y-positions[12].y-.17f)<.001f,"ramp contact");
            Flush(1);
            Expect(pages[0].mesh.GetIndexCount(0)==24,"four quads");
            int capacity=Capacity*pages.Length;
            for(int i=0;i<=capacity;i++)At(330,-100-i*.4f);
            Flush(2);
            Expect(slot==0 && count==4 && pages[0].mesh.vertexCount==16,"bounded reuse");
            Expect(pages[0].mesh.bounds.size.z<2,"culled bounds on reuse");
            Expire(3+Lifetime);
            foreach(var page in pages)Expect(!page.renderer.enabled,"expired page");
            Expect(count==0 && !tires[2].active,"expired contact");
            Debug.Log("ABQ TIRE TRACKS OK: pavement, taper, gaps, sand, slope, ring "+capacity+", expiry");
        }
    }

    public static class TireTracksCheck
    {
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
            using var tracks=new TireTracks(.107f);
            tracks.CheckStrips();
        }
    }
}
#endif
