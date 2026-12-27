using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    internal enum TraversalSoundCue : byte { Takeoff, LeftHand, RightHand, FootBrace, Cloth, Effort, Landing }
    internal enum TraversalSoundMaterial : byte { Concrete, Brick, Stone, Metal, Wood, Earth, Asphalt, Tile, Carpet, Grass }

    // One session-owned emitter bank. Only accepted phase/contact events call
    // this object. Actual point and collider come from the traversal survey.
    internal sealed class TraversalAudio : IDisposable
    {
        const int Variations=4, PhysicalVoices=4, ClothVoice=4, EffortVoice=5;
        static readonly string[] ShoeNames={"concrete","concrete","tile","metal","wood","gravel","asphalt","tile","carpet","grass"};
        static readonly string[] ContactNames={"concrete","brick","stone","metal","wood","earth"};
        static readonly int[] Family={0,1,2,3,4,5,0,2,5,5};
        static readonly float[] MinimumInterval={.16f,.12f,.12f,.17f,.19f,.42f,.18f};
        readonly Transform owner;
        readonly GameObject root;
        readonly AudioSource[] voices=new AudioSource[6];
        readonly float[] voiceStarted=new float[PhysicalVoices], nextCue=new float[7];
        readonly AudioClip[,] shoes=new AudioClip[10,Variations], palms=new AudioClip[6,Variations],
            braces=new AudioClip[6,Variations], soft=new AudioClip[2,Variations];
        readonly int[] lastShoe=new int[10], lastPalm=new int[6], lastBrace=new int[6], lastSoft=new int[2];
        readonly System.Random random=new System.Random();
        int nextVoice;
        bool disposed;
        internal int PlayedCount {get; private set;}
        internal int SuppressedCount {get; private set;}
        internal TraversalSoundCue LastCue {get; private set;}
        internal TraversalSoundMaterial LastMaterial {get; private set;}

        internal TraversalAudio(Transform owner)
        {
            this.owner=owner;
            root=new GameObject("Traversal | Spatial contacts");
            // Contact on a wall is anchored in world space even after the
            // hero has moved. The owning Walk disposes the complete bank.
            for(int i=0;i<voices.Length;i++)
            {
                var obj=new GameObject(i<PhysicalVoices?"Material contact "+i:i==ClothVoice?"Cloth movement":"Breath effort");
                obj.transform.SetParent(root.transform,false);
                var source=obj.AddComponent<AudioSource>();voices[i]=source;
                source.playOnAwake=false;source.loop=false;source.dopplerLevel=0;
                source.spatialBlend=i<PhysicalVoices?1f:.8f;
                source.rolloffMode=AudioRolloffMode.Linear;
                source.minDistance=1.65f;source.maxDistance=i<PhysicalVoices?15f:8f;
                source.spread=i<PhysicalVoices?12:42;source.priority=i<PhysicalVoices?88:116;
                source.ignoreListenerPause=false;source.ignoreListenerVolume=false;
            }
            Array.Fill(lastShoe,-1);Array.Fill(lastPalm,-1);Array.Fill(lastBrace,-1);Array.Fill(lastSoft,-1);
            Array.Fill(nextCue,float.NegativeInfinity);Array.Fill(voiceStarted,float.NegativeInfinity);
            for(int i=0;i<ShoeNames.Length;i++)Load(shoes,i,"Steps/"+ShoeNames[i]+"_");
            for(int i=0;i<ContactNames.Length;i++)
            {
                Load(palms,i,"TraversalAudio/palm_"+ContactNames[i]+"_");
                Load(braces,i,"TraversalAudio/brace_"+ContactNames[i]+"_");
            }
            Load(soft,0,"TraversalAudio/cloth_");Load(soft,1,"TraversalAudio/effort_");
        }

        static void Load(AudioClip[,] bank,int row,string path)
        {
            for(int i=0;i<Variations;i++)bank[row,i]=Resources.Load<AudioClip>(path+i);
        }

        static TraversalSoundMaterial? Label(string name)
        {
            if(string.IsNullOrEmpty(name))return null;
            bool Has(string part)=>name.IndexOf(part,StringComparison.OrdinalIgnoreCase)>=0;
            if(Has("brick")||Has("terracotta"))return TraversalSoundMaterial.Brick;
            if(Has("asphalt")||Has("bitumen"))return TraversalSoundMaterial.Asphalt;
            if(Has("carpet")||Has("rug"))return TraversalSoundMaterial.Carpet;
            if(Has("grass")||Has("lawn"))return TraversalSoundMaterial.Grass;
            if(Has("concrete")||Has("cement")||Has("cinderblock"))return TraversalSoundMaterial.Concrete;
            if(Has("gravel")||Has("soil")||Has("dirt")||Has("earth")||Has("sand_")||Has(" sand"))
                return TraversalSoundMaterial.Earth;
            if(Has("wood")||Has("timber")||Has("plank")||Has("plywood")||Has("oak")||Has("cedar"))
                return TraversalSoundMaterial.Wood;
            if(Has("metal")||Has("steel")||Has("iron")||Has("aluminum")||Has("aluminium")||
                Has("grate")||Has("chainlink")||Has("chain_link")||Has("wire")||Has("tin_roof"))
                return TraversalSoundMaterial.Metal;
            if(Has("tile")||Has("ceramic"))return TraversalSoundMaterial.Tile;
            if(Has("stone")||Has("cobble")||Has("granite")||Has("slate")||Has("rock"))
                return TraversalSoundMaterial.Stone;
            return null;
        }

        internal static TraversalSoundMaterial MaterialAt(Collider surface,Vector3 position)
        {
            if(!surface)return TraversalSoundMaterial.Concrete;
            var label=surface.sharedMaterial?Label(surface.sharedMaterial.name):null;
            if(label.HasValue)return label.Value;
            label=Label(surface.name);
            if(label.HasValue)return label.Value;
            var renderer=surface.GetComponent<Renderer>();
            if(!renderer && surface.transform.parent)renderer=surface.transform.parent.GetComponent<Renderer>();
            if(renderer && renderer.sharedMaterial)
            {
                label=Label(renderer.sharedMaterial.name);
                if(label.HasValue)return label.Value;
            }
            if(surface.transform.parent)
            {
                label=Label(surface.transform.parent.name);
                if(label.HasValue)return label.Value;
            }
            // Existing map-aware policy also handles shared slabs/roads.
            return Footsteps.At(surface.name,position,FootSurfaceKind.Unknown) switch
            {
                Footsteps.Surface.Asphalt=>TraversalSoundMaterial.Asphalt,
                Footsteps.Surface.Carpet=>TraversalSoundMaterial.Carpet,
                Footsteps.Surface.Grass=>TraversalSoundMaterial.Grass,
                Footsteps.Surface.Gravel=>TraversalSoundMaterial.Earth,
                Footsteps.Surface.Metal=>TraversalSoundMaterial.Metal,
                Footsteps.Surface.Tile=>TraversalSoundMaterial.Tile,
                Footsteps.Surface.Wood=>TraversalSoundMaterial.Wood,
                _=>TraversalSoundMaterial.Concrete
            };
        }

        AudioClip Pick(AudioClip[,] bank,int row,int[] last)
        {
            int index=last[row]<0?random.Next(Variations):(last[row]+1+random.Next(Variations-1))%Variations;
            for(int i=0;i<Variations;i++,index=(index+1)%Variations)
            {
                var clip=bank[row,index];if(!clip)continue;
                last[row]=index;return clip;
            }
            return null;
        }

        AudioSource SelectVoice(TraversalSoundCue cue,float now)
        {
            if(cue==TraversalSoundCue.Cloth)return voices[ClothVoice].isPlaying?null:voices[ClothVoice];
            if(cue==TraversalSoundCue.Effort)return voices[EffortVoice].isPlaying?null:voices[EffortVoice];
            for(int i=0;i<PhysicalVoices;i++)
            {
                int slot=(nextVoice+i)%PhysicalVoices;
                if(!voices[slot] || voices[slot].isPlaying)continue;
                voiceStarted[slot]=now;nextVoice=(slot+1)%PhysicalVoices;return voices[slot];
            }
            // Preserve fixed contact origins. Only the landing cue may reclaim
            // the oldest playing physical source under exceptional overlap.
            if(cue!=TraversalSoundCue.Landing)return null;
            int oldest=0;
            for(int i=1;i<PhysicalVoices;i++)if(voiceStarted[i]<voiceStarted[oldest])oldest=i;
            var voice=voices[oldest];if(!voice)return null;
            voice.Stop();voiceStarted[oldest]=now;nextVoice=(oldest+1)%PhysicalVoices;return voice;
        }

        internal void Contact(TraversalSoundCue cue,Collider surface,Vector3 position,float intensity=1f)
        {
            int index=(int)cue;
            if(disposed || !owner || !root || !root.activeInHierarchy ||
                AudioListener.pause || AudioListener.volume<=0f || Time.timeScale<=0f ||
                intensity<=.01f || !float.IsFinite(intensity) || index>=nextCue.Length ||
                !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z))return;
            float now=Time.time;
            if(now<nextCue[index]){SuppressedCount++;return;}
            var material=(cue==TraversalSoundCue.Cloth || cue==TraversalSoundCue.Effort)
                ? TraversalSoundMaterial.Concrete : MaterialAt(surface,position);
            int row=(int)material,family=Family[row];
            AudioClip clip;float gain,pitch;
            switch(cue)
            {
                case TraversalSoundCue.Takeoff:clip=Pick(shoes,row,lastShoe);gain=.55f;pitch=1.035f;break;
                case TraversalSoundCue.LeftHand:
                case TraversalSoundCue.RightHand:clip=Pick(palms,family,lastPalm);gain=.45f;pitch=1.025f;break;
                case TraversalSoundCue.FootBrace:clip=Pick(braces,family,lastBrace);gain=.49f;pitch=.97f;break;
                case TraversalSoundCue.Landing:clip=Pick(shoes,row,lastShoe);gain=.72f;pitch=.90f;break;
                case TraversalSoundCue.Cloth:clip=Pick(soft,0,lastSoft);gain=.28f;pitch=1f;break;
                case TraversalSoundCue.Effort:clip=Pick(soft,1,lastSoft);gain=.31f;pitch=.97f;break;
                default:return;
            }
            if(!clip && (cue is TraversalSoundCue.LeftHand or TraversalSoundCue.RightHand or TraversalSoundCue.FootBrace))
            {clip=Pick(shoes,row,lastShoe);gain*=.63f;}
            if(!clip){SuppressedCount++;return;}
            var voice=SelectVoice(cue,now);
            if(!voice || !voice.isActiveAndEnabled){SuppressedCount++;return;}
            nextCue[index]=now+MinimumInterval[index];
            intensity=Mathf.Clamp01(intensity);
            float variation=.92f+.15f*(float)random.NextDouble();
            if(material is TraversalSoundMaterial.Carpet or TraversalSoundMaterial.Grass)gain*=.78f;
            else if(material==TraversalSoundMaterial.Earth)gain*=.92f;
            voice.transform.position=position;
            voice.pitch=pitch*variation*Mathf.Lerp(1.055f,.95f,intensity);
            voice.PlayOneShot(clip,Mathf.Clamp01(gain*Mathf.Lerp(.30f,1f,intensity)));
            LastCue=cue;LastMaterial=material;PlayedCount++;
        }

        public void Dispose()
        {
            if(disposed)return;disposed=true;
            foreach(var source in voices)if(source)source.Stop();
            if(root)Object.Destroy(root);
            // Imported shared clips belong to Unity's asset cache, not us.
        }
    }
}
