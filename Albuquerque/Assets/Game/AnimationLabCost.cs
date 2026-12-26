using System;
using System.Diagnostics;
using UnityEngine;

namespace ABQ
{
    // Instruments ONLY the command-line lab. This measures the calling thread,
    // not GPU time or the entire animation/physics system.
    internal static class AnimationLabCost
    {
        internal static readonly bool Enabled=Probe.Active && Array.IndexOf(Environment.GetCommandLineArgs(),"-abqAnimationLab")>=0;
        struct Slot{internal int Frame,N;internal long Start,Baseline,Ticks,Bytes;}
        static readonly Slot[] slots=Enabled?new Slot[6]:null;
        static readonly bool hasGc=Enabled&&GcAvailable();
        static bool GcAvailable(){try {return GC.GetAllocatedBytesForCurrentThread()>=0;}
            catch(NotImplementedException){return false;}catch(PlatformNotSupportedException){return false;}}
        internal static void Begin(int id){
            if(!Enabled)return;ref var s=ref slots[id];int frame=Time.frameCount;
            if(s.Frame!=frame){s=default;s.Frame=frame;}
            s.Baseline=hasGc?GC.GetAllocatedBytesForCurrentThread():-1;s.Start=Stopwatch.GetTimestamp();
        }
        internal static void End(int id){
            if(!Enabled)return;long now=Stopwatch.GetTimestamp();ref var s=ref slots[id];
            if(s.Start==0||s.Frame!=Time.frameCount)return;
            s.Ticks+=now-s.Start;s.Start=0;if(hasGc)s.Bytes+=Math.Max(0,GC.GetAllocatedBytesForCurrentThread()-s.Baseline);s.N++;
        }
        internal readonly struct Scope:IDisposable{
            readonly int slot;
            internal Scope(int index){slot=index;Begin(index);}
            public void Dispose(){if(Enabled)End(slot);}
        }
        internal static Scope Open(int id)=>Enabled?new Scope(id):default;
        internal static void Read(int id,out long nanos,out long bytes){
            nanos=bytes=-1;if(!Enabled)return;ref var s=ref slots[id];
            if(s.Frame!=Time.frameCount||s.N==0)return;
            nanos=(long)(s.Ticks*(1.0e9/Stopwatch.Frequency));if(hasGc)bytes=s.Bytes;
        }
    }
}