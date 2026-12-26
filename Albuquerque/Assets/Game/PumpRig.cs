using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // One temporary rig for the actual handle taken from its holster. Geometry
    // stays in a small local coordinate frame even at the distant lots.
    internal sealed class PumpRig : System.IDisposable
    {
        const int Rings=25,Sides=7;
        readonly FuelStations.Outlet outlet;
        readonly Transform socket,hinge,line;
        readonly Mesh mesh;
        internal readonly PumpMeter Meter;
        readonly Vector3[] vertices=new Vector3[Rings*Sides];
        readonly Vector3[] normals=new Vector3[Rings*Sides];
        readonly AudioSource motor,click;
        readonly Vector3[] points=new Vector3[Rings];
        readonly Vector2[] circle=new Vector2[Sides];
        internal Vector3 Port=>socket.position;
        internal Vector3 Inserted=>Port+socket.forward*.303f-Vector3.up*.053f;
        internal Quaternion Angle=>Quaternion.LookRotation(-socket.forward)*Quaternion.Euler(53,0,0);
        internal bool Pumping { set { if(value && !motor.isPlaying)motor.Play();else if(!value)motor.Stop(); } }

        public PumpRig(FuelStations.Outlet pump,Transform car,Vector3 port)
        {
            outlet=pump;
            Meter=new PumpMeter(pump);
            var nozzle=pump.grip;
            socket=new GameObject("Filler neck").transform;
            socket.SetParent(car,false);
            socket.SetPositionAndRotation(port,Quaternion.LookRotation(-car.right));
            void Piece(Transform parent,string name,float x,float z,float diameter,float thickness,Material finish)
            {
                var obj=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                var contact=obj.GetComponent<Collider>();
                contact.enabled=false;
                Release(contact);
                obj.name=name;
                obj.transform.SetParent(parent,false);
                obj.transform.localPosition=new Vector3(x,0,z);
                obj.transform.localRotation=Quaternion.Euler(90,0,0);
                obj.transform.localScale=new Vector3(diameter,thickness*.5f,diameter);
                obj.GetComponent<Renderer>().sharedMaterial=finish;
            }
            Piece(socket,"Bezel",0,-.021f,.207f,.065f,pump.rubber);
            Piece(socket,"Ring",0,.013f,.108f,.015f,pump.steel);
            Piece(socket,"Throat",0,.022f,.075f,.006f,pump.rubber);
            hinge=new GameObject("Fuel door hinge").transform;
            hinge.SetParent(socket,false);
            hinge.localPosition=new Vector3(-.109f,0,.032f);
            Piece(hinge,"Fuel door",.109f,0,.21f,.013f,pump.steel);
            Piece(hinge,"Sealing ring",.109f,-.008f,.118f,.006f,pump.rubber);
            motor=FuelStations.Spatial(socket,"Flow",6);
            motor.volume=.23f;
            var tap=new GameObject("Nozzle latch").transform;
            tap.SetParent(nozzle,false);
            click=FuelStations.Spatial(tap,"Latch",7);
            click.loop=false;click.volume=.38f;
            line=new GameObject("Unreeled hose",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            line.position=pump.coupling;
            line.GetComponent<MeshRenderer>().sharedMaterial=pump.rubber;
            mesh=new Mesh{name="Flexible hose"};
            mesh.MarkDynamic();
            line.GetComponent<MeshFilter>().sharedMesh=mesh;
            var triangles=new int[(Rings-1)*Sides*6];
            var uv=new Vector2[vertices.Length];
            int k=0;
            for(int j=0;j<Sides;j++)
            {
                float a=j*Mathf.PI*2/Sides;
                circle[j]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                for(int i=0;i<Rings;i++)
                {
                    int u=i*Sides+j,v=i*Sides+(j+1)%Sides;
                    uv[u]=new Vector2((float)j/Sides,i*.12f);
                    if(i==Rings-1)continue;
                    triangles[k++]=u;triangles[k++]=v;triangles[k++]=v+Sides;
                    triangles[k++]=u;triangles[k++]=v+Sides;triangles[k++]=u+Sides;
                }
            }
            mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles;
            pump.loop.gameObject.SetActive(false);
            Pose(nozzle.position,nozzle.rotation,0);
        }

        internal void Latch(float pitch)
        {
            click.pitch=pitch;
            click.Play();
        }

        internal void Pose(Vector3 palm,Quaternion orientation,float open)
        {
            hinge.localRotation=Quaternion.Euler(0,-106*open,0);
            outlet.grip.SetPositionAndRotation(palm,orientation);
            Vector3 end=outlet.grip.TransformPoint(0,-.195f,-.043f)-line.position;
            Vector3 start=outlet.normal*.78f-Vector3.up*.41f;
            start.z=-.35f*outlet.normal.x;
            float sag=Mathf.Lerp(1.48f,.25f,Mathf.InverseLerp(.6f,4.9f,end.magnitude));
            for(int i=0;i<Rings;i++)
            {
                float t=i/(Rings-1f),u=1-t;
                Vector3 p=3*u*u*t*start+3*u*t*t*(end-Vector3.up*.55f)+t*t*t*end;
                p.y=Mathf.Max(-2.187f,p.y-4*u*t*sag);
                points[i]=p;
            }
            Vector3 axis=Vector3.forward;
            for(int i=0;i<Rings;i++)
            {
                Vector3 tangent=(points[Mathf.Min(i+1,Rings-1)]-points[Mathf.Max(0,i-1)]).normalized;
                axis=Vector3.ProjectOnPlane(axis,tangent).normalized;
                Vector3 y=Vector3.Cross(tangent,axis);
                for(int j=0;j<Sides;j++)
                {
                    int index=i*Sides+j;
                    var n=axis*circle[j].x+y*circle[j].y;
                    normals[index]=n;
                    vertices[index]=points[i]+n*.024f;
                }
            }
            mesh.vertices=vertices;mesh.normals=normals;mesh.RecalculateBounds();
        }

        internal static void Release(Object item)
        {
            if(Application.isPlaying)Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        public void Dispose()
        {
            Meter.Dispose();
            if(click)Release(click.gameObject);
            if(outlet.grip)outlet.Restore();
            if(socket)Release(socket.gameObject);
            if(line)Release(line.gameObject);
            if(mesh)Release(mesh);
        }
    }
}
