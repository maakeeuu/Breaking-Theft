using UnityEngine;
using UnityEngine.SceneManagement;

namespace ABQ
{
    // Private additive calibration scene. Created only by explicit -abqTest -abqAnimationLab.
    // Nothing is registered in build settings and no live scene/prefab gets edited.
    sealed class AnimationLabCourse
    {
        internal readonly Vector3 Origin = new Vector3(42,26,-100);
        internal readonly Scene Scene;
        readonly GameObject root;
        readonly Material gray, blue, warm, pale, dark;
        const float stairRun=.37f;
        internal const int Steps=8;
        internal AnimationLabCourse()
        {
            Scene=SceneManager.CreateScene("VEX Internal Animation Laboratory");
            root=new GameObject("Metre grid and contact fixtures");
            SceneManager.MoveGameObjectToScene(root,Scene);
            root.transform.position=Origin;
            var shader=Shader.Find("HDRP/Lit");
            if(!shader) throw new System.InvalidOperationException("Missing HDRP/Lit calibration shader");
            Material New(string name, Color c){
                var m=new Material(shader){name="QA "+name};
                m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.22f);return m;
            }
            gray=New("Concrete",new Color(.31f,.34f,.36f)); blue=New("Slate",new Color(.18f,.31f,.40f));
            warm=New("Sand",new Color(.50f,.36f,.20f)); pale=New("Grid",new Color(.81f,.81f,.72f)); dark=New("Asphalt",new Color(.15f,.16f,.17f));
            Box("Concrete test floor",new Vector3(0,-.18f,13),new Vector3(34,.36f,64),gray);
            // 1 m longitudinal / 5 m transverse ticks; no collision on paint.
            for(int z=-16;z<=44;z++){bool five=z%5==0;
                Box("Metre "+z,new Vector3(-2,.005f,z),new Vector3(five?1f:.22f,.01f,.025f),pale,false);}
            Stairs(4,.145f);Stairs(8,.19f);
            Ramp(-4,8,.95f);Ramp(-8,8,1.8f);
            Box("Low curb",new Vector3(11,.065f,1),new Vector3(2,.13f,.45f),gray);
            Box("Low vault rail",new Vector3(11,.4f,5),new Vector3(2,.80f,.23f),blue);
            Box("Fence clearance",new Vector3(11,.68f,8),new Vector3(2,1.36f,.24f),blue);
            Box("Fall ledge 0.8 m",new Vector3(-13,.4f,1),new Vector3(2,.8f,3.8f),warm);
            Box("Fall ledge 1.5 m",new Vector3(-13,.75f,9),new Vector3(2,1.5f,3.8f),warm);
            foreach(float x in new[]{10.35f,11.65f})Box("Narrow passage",new Vector3(x,1f,14),new Vector3(.15f,2,3.5f),gray);
            // Geometry/clearance bucks deliberately are not claimed as working doors/cars.
            // Verify interactions separately at the five real F6 destinations.
            Box("Table worktop",new Vector3(-10,.73f,19),new Vector3(1.6f,.10f,.8f),warm);
            foreach(float x in new[]{-10.65f,-9.35f})foreach(float z in new[]{18.71f,19.29f})
                Box("Table leg",new Vector3(x,.34f,z),new Vector3(.1f,.68f,.1f),warm);
            for(int s=0;s<2;s++){float x=-13+s*4,w=s==0?.58f:1.75f;
                Box(s==0?"Chair seat":"Sofa seat",new Vector3(x,.25f,23),new Vector3(w,.5f,.64f),blue);
                Box("Back support",new Vector3(x,.67f,23.27f),new Vector3(w,.34f,.10f),blue);}
            foreach(int i in new[]{0,1}){float x=8+i*4,w=i==0?1.64f:2.08f;
                Box("Vehicle size buck "+i,new Vector3(x,.44f,27),new Vector3(w,.88f,i==0?3.7f:4.7f),dark);
                Box("Roof clearance buck "+i,new Vector3(x,1.03f,27),new Vector3(w-.21f,i==0?.30f:.53f,2.1f),blue);}
            Physics.SyncTransforms();
        }
        void Box(string n,Vector3 c,Vector3 size,Material m,bool solid=true,float pitch=0){
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;
            o.transform.SetParent(root.transform,false);o.transform.localPosition=c;
            o.transform.localRotation=Quaternion.Euler(pitch,0,0);o.transform.localScale=size;
            o.GetComponent<MeshRenderer>().sharedMaterial=m;o.GetComponent<BoxCollider>().enabled=solid;
        }
        void Ramp(float x,float run,float rise){
            float len=Mathf.Sqrt(run*run+rise*rise);
            float a=Mathf.Atan2(rise,run)*Mathf.Rad2Deg;
            // Shift perpendicular half-thickness so the upper face runs (z,y)=(0,0)..(run,rise).
            var normal=Quaternion.Euler(-a,0,0)*Vector3.up;
            Box("Concrete ramp "+a.ToString("F0"),new Vector3(x,rise*.5f,run*.5f)-normal*.10f,
                new Vector3(2.4f,.20f,len),blue,true,-a);
            Box("Ramp landing",new Vector3(x,rise*.5f,run+1),new Vector3(2.4f,rise,2),blue);
        }
        void Stairs(float x,float rise){
            for(int i=0;i<Steps;i++){float h=(i+1)*rise;
                Box("Concrete tread "+(i+1),new Vector3(x,h*.5f,(i+.5f)*stairRun),
                    new Vector3(2.4f,h,stairRun),i%2==0?gray:blue);}
            float top=Steps*rise;
            Box("Stair landing",new Vector3(x,top*.5f,Steps*stairRun+1.5f),new Vector3(2.4f,top,3),gray);
        }
        internal void Dispose(){
            if(Scene.IsValid()&&Scene.isLoaded)SceneManager.UnloadSceneAsync(Scene);
            foreach(var m in new[]{gray,blue,warm,pale,dark})if(m)Object.Destroy(m);
        }
    }
}