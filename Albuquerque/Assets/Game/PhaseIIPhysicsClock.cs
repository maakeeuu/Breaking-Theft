using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
namespace ABQ
{
    // Bounded opt-in synchronous main-thread duration around Unity's actual
    // fixed 3D PhysicsFixedUpdate PlayerLoop node. It includes worker waits,
    // contacts and callbacks inside this node, not isolated PhysX worker CPU.
    internal sealed class PhaseIIPhysicsClock:IDisposable
    {
        struct BeginScope{} struct EndScope{} struct BeginSkin{} struct EndSkin{}
        readonly PlayerLoopSystem prior;
        readonly List<double> samples=new List<double>(12000);
        readonly List<double> skinSamples=new List<double>(16000);
        long skinStamp;
        long stamp; internal bool Ready{get;private set;}
        internal PhaseIIPhysicsClock(){
            prior=PlayerLoop.GetCurrentPlayerLoop();var active=prior;
            // Single cloned PlayerLoop; preserve the current loop, order and all existing delegates.
            if(Insert(ref active,typeof(FixedUpdate.PhysicsFixedUpdate),typeof(BeginScope),Begin,typeof(EndScope),End)){
                Insert(ref active,typeof(PostLateUpdate.UpdateAllSkinnedMeshes),typeof(BeginSkin),SkinStart,typeof(EndSkin),SkinStop);
                PlayerLoop.SetPlayerLoop(active);Ready=true;
            }
        }
        bool Insert(ref PlayerLoopSystem parent,Type target,Type beginType,PlayerLoopSystem.UpdateFunction begin,Type endType,PlayerLoopSystem.UpdateFunction end){
            var old=parent.subSystemList;if(old==null)return false;
            for(int i=0;i<old.Length;i++){
                if(old[i].type==target){
                    var next=new PlayerLoopSystem[old.Length+2];
                    Array.Copy(old,0,next,0,i);
                    next[i]=new PlayerLoopSystem{type=beginType,updateDelegate=begin};
                    next[i+1]=old[i];next[i+2]=new PlayerLoopSystem{type=endType,updateDelegate=end};
                    Array.Copy(old,i+1,next,i+3,old.Length-i-1);
                    parent.subSystemList=next;return true;
                }
                var item=old[i];if(Insert(ref item,target,beginType,begin,endType,end)){var next=(PlayerLoopSystem[])old.Clone();next[i]=item;parent.subSystemList=next;return true;}
            }
            return false;
        }
        void Begin(){stamp=Stopwatch.GetTimestamp();}
        void End(){var dt=Stopwatch.GetTimestamp()-stamp;if(dt>=0)samples.Add(dt*(1000.0/Stopwatch.Frequency));}
        void SkinStart(){skinStamp=Stopwatch.GetTimestamp();}
        void SkinStop(){var dt=Stopwatch.GetTimestamp()-skinStamp;if(dt>=0)skinSamples.Add(dt*(1000.0/Stopwatch.Frequency));}
        internal void Save(string path){
            using var w=new System.IO.StreamWriter(path,false);
            using var skin=new System.IO.StreamWriter(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),"skinning-node.csv"),false);
            skin.WriteLine("skinning_update_node_inclusive_ms");foreach(var d in skinSamples)skin.WriteLine(d.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
            w.WriteLine("fixed_3d_node_inclusive_ms");foreach(var d in samples)w.WriteLine(d.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
        }
        public void Dispose(){if(Ready)PlayerLoop.SetPlayerLoop(prior);Ready=false;}
    }
}