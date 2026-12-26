using System;
using UnityEngine;
namespace ABQ {
    // Standalone test of shipping solver using actual managed Unity vectors/quaternions,
    // the measured Phase II Blender rest pivots, and no Unity player/editor process.
    internal static class ChainContract {
        static int samples,errors; static float peakEnd,peakHinge,peakPole;
        static void Check(bool ok,string s){if(!ok){if(errors<10)Console.WriteLine("FAIL "+s);errors++;}}
        static float Distance(Vector3 a,Vector3 b)=>(a-b).magnitude;
        static public int Main(){
            foreach(bool leg in new[]{true,false})foreach(float side in new[]{-1f,1f}){
                Vector3 u=leg?new Vector3(side*.02079f,-.40099f,.01931f):new Vector3(side*.06683f,-.25545f,-.03787f);
                Vector3 v=leg?new Vector3(side*.03936f,-.40545f,-.01931f):new Vector3(side*.02005f,-.28366f,.06312f);
                float a=u.magnitude,b=v.magnitude; var rest=(u+v).normalized;
                AnatomySolveSample prev=default;
                for(int i=0;i<960;i++){
                    float t=i/60f;var axis=(AnatomicalChain.Around(165f*Mathf.Sin(.5f*t),Vector3.right)*rest).normalized;
                    float len=(a+b)*(.67f+.48f*Mathf.Sin(2.4f*t));
                    // Cross a real singular pole/facing direction from both sides; no
                    // scalar epsilon or unchanged input would exercise this.
                    var pole=axis+Vector3.forward*(.58f*Mathf.Sin(t*2.7f));
                    if(i%240==65)pole=axis;
                    bool ok=AnatomicalChain.TrySolve(u,v,a,b,axis*len,pole,leg,side,1f/60f,i,prev,out var s,out var A,out var B);
                    Check(ok,"solve");if(!ok)continue;samples++;
                    Vector3 one=A*u,two=B*v; var tip=one+two;
                    float de=Mathf.Abs(Distance(tip,axis*len)-s.ReachError);
                    peakEnd=Mathf.Max(peakEnd,de);
                    Check(de<.0002f,"end closure "+de);
                    Check(Mathf.Abs(one.magnitude-a)<.00001f&&Mathf.Abs(two.magnitude-b)<.00001f,"bone lengths");
                    var normal=Vector3.Cross(u,v).normalized;float hinge=(A*normal-B*normal).magnitude;
                    peakHinge=Mathf.Max(peakHinge,hinge);Check(hinge<.001f,"axial violation "+hinge);
                    Check(Vector3.Dot(Vector3.Cross(one,two),A*normal)>=-.00001f,"hyperextension");
                    Check(s.Flex>2f&&s.Flex<151.6f,"anatomical reach "+s.Flex);
                    if(prev.Valid){var trans=AnatomicalChain.Arc(prev.Axis,s.Axis,prev.Pole)*prev.Pole;
                        float ang=Mathf.Abs(AnatomicalChain.Signed(trans,s.Pole,s.Axis));peakPole=Mathf.Max(peakPole,ang);
                        Check(ang<=(leg?520f:700f)/60f+.02f,"pole flip "+ang);}
                    prev=s;
                }
                foreach(float d in new[]{179.9f,179.99f,180f,180.01f,180.1f}){
                    var desired=AnatomicalChain.Around(d,Vector3.right)*Vector3.up;
                    var rr=AnatomicalChain.Arc(Vector3.up,desired,Vector3.forward);
                    Check((rr*Vector3.up-desired).magnitude<.00003f,"antipodal closure");
                }
                prev=default;
                var restPole=AnatomicalChain.Flat(u,rest).normalized;
                float residual=0;
                for(int i=0;i<60;i++){
                    var jiggle=AnatomicalChain.Around((i%2==0?1f:-1f)*.90f,rest)*restPole;
                    AnatomicalChain.TrySolve(u,v,a,b,rest*(a+b),jiggle,leg,side,1f/60f,i,prev,out var s,out _,out _);
                    if(prev.Valid && i>18)residual=Mathf.Max(residual,Mathf.Abs(AnatomicalChain.Signed(prev.Pole,s.Pole,rest)));
                    prev=s;
                }
                Check(residual<.23f,"near-extension pole tremor, filtered="+residual+" deg vs 1.8 deg raw");
                Console.WriteLine((leg?"leg":"arm")+side+" near-extension pole jitter raw=1.8 controlled="+residual);
                AnatomySolveSample z;
                Check(AnatomicalChain.TrySolve(u,v,a,b,Vector3.zero,Vector3.zero,leg,side,1f/60f,980,default,out z,out _,out _),"zero target");
                Check(!AnatomicalChain.TrySolve(u,v,a,b,new Vector3(float.NaN,0,0),Vector3.zero,leg,side,.016f,981,default,out _,out _,out _),"NaN");
                foreach(float d in new[]{-160f,-90f,-17f,0f,75f,179f}){
                    var q=AnatomicalChain.Around(d,rest);var minus=new Quaternion(-q.x,-q.y,-q.z,-q.w);
                    Check(AnatomicalChain.Twist(q,rest,out float x)&&AnatomicalChain.Twist(minus,rest,out float y)&&Mathf.Abs(x-y)<.0002f&&Mathf.Abs(d-x)<.0002f,"hemisphere");
                }
            }
            Console.WriteLine("chains="+samples+"; failures="+errors+"; peakClosure_m="+peakEnd+"; peakCommonHingeVectorError="+peakHinge+"; maxPoleDelta_deg="+peakPole);
            return errors>0?2:0;
        }
    }
}
