using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace ABQ
{
    // Eight corresponding Blender poses. Interpolate in shaft space so pouring and
    // changing the viewpoint cannot slide a finger off the item.
    internal sealed class TableHands : System.IDisposable
    {
        static readonly float[] Radii = { .009f, .022f, .040f, .060f };
        static readonly Color Rubber = new Color32(221,165,61,255);
        static readonly Color Cloth = new Color32(78,92,76,255);
        readonly Vector3[][] poses = new Vector3[8][];
        readonly Side right, leftHand;

        internal TableHands()
        {
            var data=Resources.Load<TextAsset>("NM/TableHands");
            using var stream=new BinaryReader(new MemoryStream(data.bytes));
            int count=stream.ReadInt32();
            var indices=new int[stream.ReadInt32()];
            for(int i=0;i<indices.Length;i++)indices[i]=stream.ReadUInt16();
            for(int j=0;j<poses.Length;j++)
            {
                var target=poses[j]=new Vector3[count];
                for(int i=0;i<count;i++)
                    target[i]=new Vector3(stream.ReadInt16(),stream.ReadInt16(),stream.ReadInt16())*.00001f;
            }
            var occlusion=new Color32[count];
            for(int i=0;i<count;i++)
            {
                byte v=stream.ReadByte();
                occlusion[i]=new Color32(v,v,v,255);
            }
            right=new Side(1,count,indices);
            // Reverse the mirrored winding once. Both model matrices keep positive determinants.
            for(int i=0;i<indices.Length;i+=3)(indices[i],indices[i+2])=(indices[i+2],indices[i]);
            leftHand=new Side(-1,count,indices);
            right.Glove.colors32=occlusion;
            leftHand.Glove.colors32=occlusion;
        }

        internal void Grip(BenchDraw b,bool left,Vector3 contact,Vector3 axis,float radius,float curl=1f,float roll=0)
        {
            var hand=left?leftHand:right;
            var orientation=Quaternion.FromToRotation(Vector3.up,axis)*Quaternion.AngleAxis(roll,Vector3.up);
            radius=Clamp(radius,Radii[0],Radii[3]);
            hand.Shape(poses,radius,Clamp01(curl));
            b.Mesh(hand.Glove,Matrix4x4.TRS(contact,orientation,Vector3.one),Rubber,.34f);
            hand.Bend(contact,orientation,radius);
            b.Mesh(hand.Sleeve,Matrix4x4.identity,Cloth,.11f);
        }

        public void Dispose()
        {
            Release(right.Glove); Release(right.Sleeve);
            Release(leftHand.Glove); Release(leftHand.Sleeve);
        }

        static void Release(Mesh mesh)
        {
            if(Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }

        sealed class Side
        {
            internal readonly Mesh Glove, Sleeve;
            readonly float sign;
            readonly Vector3[] hand;
            float lastRadius=-1, lastCurl=-1;
            Vector3 lastWrist;
            Quaternion lastOrientation;
            const int Rings=48, Around=32;
            readonly Vector3[] arm=new Vector3[Rings*Around];
            readonly Vector2[] section=new Vector2[Rings*Around];

            internal Side(float side,int count,int[] indices)
            {
                sign=side;
                hand=new Vector3[count];
                Glove=new Mesh { name="Work glove" };
                Glove.MarkDynamic();
                Glove.vertices=hand;
                Glove.triangles=indices;
                Sleeve=new Mesh { name="Work shirt" };
                Sleeve.MarkDynamic();
                var triangles=new int[(Rings-1)*Around*6];
                var shading=new Color32[arm.Length];
                int n=0;
                for(int j=0;j<Rings;j++)
                {
                    float t=(float)j/(Rings-1);
                    for(int i=0;i<Around;i++)
                    {
                        float a=i*PI*2/Around;
                        // Close-set pleats emerge from under the rolled lip and flatten toward the elbow.
                        float v=t+.025f*Sin(a*3+9*t);
                        float roll=.005f*Exp(-Pow((t-.085f)*48,2));
                        float fold=.0022f*Sin(65*v)+.0027f*Cos(a*7+6*t)+.0021f*Sin(a*11);
                        float r=.028f+SmoothStep(0,.026f,t*5)+roll+SmoothStep(0,fold,t*9);
                        int k=j*Around+i;
                        section[k]=new Vector2(Cos(a)*r,Sin(a)*r*(1.15f-.15f*t));
                        byte light=(byte)Clamp(250f+Min(0,fold)*6000f-64f*Exp(-t*18f),0,255);
                        shading[k]=new Color32(light,light,light,255);
                        if(j==0)continue;
                        int k1=j*Around+(i+1)%Around;
                        triangles[n++]=k-Around; triangles[n++]=k1-Around; triangles[n++]=k;
                        triangles[n++]=k; triangles[n++]=k1-Around; triangles[n++]=k1;
                    }
                }
                Sleeve.vertices=arm;
                Sleeve.triangles=triangles;
                Sleeve.colors32=shading;
            }

            internal void Shape(Vector3[][] poses,float radius,float curl)
            {
                if(lastRadius==radius && lastCurl==curl)return;
                lastRadius=radius;
                lastCurl=curl;
                int k=radius<Radii[1]?0:radius<Radii[2]?1:2;
                float mix=InverseLerp(Radii[k],Radii[k+1],radius);
                for(int i=0;i<hand.Length;i++)
                {
                    var p=Vector3.LerpUnclamped(poses[k][i],poses[k+1][i],mix);
                    var q=Vector3.LerpUnclamped(poses[k+4][i],poses[k+5][i],mix);
                    var v=Vector3.LerpUnclamped(p,q,curl);
                    v.x*=sign;
                    hand[i]=v;
                }
                Glove.vertices=hand;
                Glove.RecalculateNormals();
                Glove.RecalculateBounds();
            }

            internal void Bend(Vector3 contact,Quaternion orientation,float radius)
            {
                Vector3 wrist=contact+orientation*new Vector3(sign*(radius+.033f),-.003f,-.095f);
                if(wrist.Equals(lastWrist) && orientation.Equals(lastOrientation))return;
                lastWrist=wrist;
                lastOrientation=orientation;
                Vector3 elbow=new(sign*.48f,.108f,-.72f);
                Vector3 start=orientation*Vector3.back*.091f;
                Vector3 forearm=elbow-wrist-start;
                Vector3 up=orientation*Vector3.up;
                for(int j=0;j<Rings;j++)
                {
                    float u=(float)j/(Rings-1);
                    float t=u*(.77f+.23f*u);
                    Vector3 middle=wrist+start*(2*t-t*t)+forearm*t*t;
                    Vector3 direction=Vector3.Lerp(start,forearm,t).normalized;
                    Vector3 across=Vector3.Cross(up,direction).normalized;
                    up=Vector3.Cross(direction,across);
                    for(int i=0;i<Around;i++)
                    {
                        int k=j*Around+i;
                        arm[k]=middle+across*section[k].x+up*section[k].y;
                    }
                }
                Sleeve.vertices=arm;
                Sleeve.RecalculateNormals();
                Sleeve.RecalculateBounds();
            }
        }
    }
}
