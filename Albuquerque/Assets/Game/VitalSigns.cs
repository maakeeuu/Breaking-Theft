using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed partial class VitalSigns : System.IDisposable
    {
        sealed class Condition
        {
            internal readonly int Max;
            internal float Hp, Rest, Relief;
            internal int Kits=2, Pills=3;
            internal Condition(int maximum) { Max=maximum; Hp=maximum; }
        }

        readonly Condition walter=new(100), jesse=new(115);
        readonly Walk walk;
        readonly Cast cast;
        readonly HealthAudio sound;
        readonly InjuryMarks marks;
        readonly ColorAdjustments color;
        readonly Vignette vignette;
        readonly float saturation, darkness;
        Condition Current => cast.IsJesse?jesse:walter;
        internal int Max => Current.Max;
        internal int Hp => Mathf.CeilToInt(Current.Hp);
        internal float Fraction => Current.Hp/Max;
        internal float Injury => Current.Relief>0?0:Mathf.InverseLerp(.36f,.15f,Fraction);
        internal float Relief => Current.Relief;
        internal float Air { get; private set; }=1;
        internal float Flash { get; private set; }
        internal float Elapsed { get; private set; }
        internal int Fee { get; private set; }
        internal bool Dead => Current.Hp<=0;
        internal bool Drowned { get; private set; }
        internal int Count(bool pills) => pills?Current.Pills:Current.Kits;
        internal bool Usable(bool pills) => !Dead && Count(pills)>0 && Hp<Max && (!pills || Relief<=0);

        internal VitalSigns(Walk walk)
        {
            this.walk=walk;
            cast=walk.GetComponent<Cast>();
            sound=new HealthAudio(walk.gameObject);
            marks=new InjuryMarks(walk.transform);
            walk.lighting.profile.TryGet(out color);
            walk.lighting.profile.TryGet(out vignette);
            saturation=color.saturation.value;
            darkness=vignette.intensity.value;
        }

        internal bool Treat(bool pills)
        {
            if(!Usable(pills))return false;
            var c=Current;
            if(pills){c.Pills--; c.Relief=30;}
            else {c.Kits--;marks.Reset(cast.IsJesse);}
            c.Hp=Mathf.Min(c.Max,c.Hp+(pills?15:55));
            sound.Heal(pills);
            return true;
        }

        internal int AfterSleep(double hours) =>
            Mathf.Min(Max,Hp+Mathf.FloorToInt(Max*(float)hours/8f));

        internal void Recover(double hours,float seconds)
        {
            var c=Current;
            c.Hp=AfterSleep(hours);
            c.Rest=Flash=0;
            c.Relief=Mathf.Max(0,c.Relief-seconds);
            if(Hp==Max)marks.Reset(cast.IsJesse);
            vignette.intensity.value=darkness+.13f*Injury;
            sound.Reset();
        }

        internal void SandboxAppearance(bool active)=>marks.Sandbox(active,cast.IsJesse);

        internal void HeroRelocated()
        {
            Air=1;
            Drowned=false;
            Flash=Elapsed=0;
            Current.Rest=0;
            marks.Sync(cast.IsJesse);
            sound.Reset();
            vignette.intensity.value=darkness+.13f*Injury;
        }

        internal void Advance(float dt,bool resting)
        {
            var c=Current;
            marks.Sync(cast.IsJesse);
            c.Relief=Mathf.Max(0,c.Relief-dt);
            Flash=Mathf.Max(0,Flash-dt*1.65f);
            bool submerged=walk.Pool.Submerged;
            float withoutAir=Mathf.Max(0,dt-12*Air);
            Air=Mathf.MoveTowards(Air,submerged?0:1,dt/(submerged?12f:3f));
            if(submerged && Air==0)
            {
                Damage(13f*withoutAir,true);
                if(Dead)return;
            }
            c.Rest=resting && !walk.Pool.Wet?c.Rest+dt:0;
            if(c.Rest>7 && Fraction<.5f)c.Hp=Mathf.Min(c.Max*.5f,c.Hp+3*Mathf.Min(dt,c.Rest-7));
            sound.Breathing(submerged?0:Mathf.Max(Injury,1-Air));
            vignette.intensity.value=darkness+.18f*Flash+.13f*Injury;
        }

        // Impact energy above a safe landing speed. Pool entry is resolved first.
        internal void Land(float speed)
        {
            if(speed>7)Damage(Mathf.Ceil(speed*speed-49),false);
        }

        // Caller supplies one capped dose for the entire articulated impact, not
        // a separate health decrement for each limb in contact with the road.
        internal void VehicleTraumaDose(float amount)=>Damage(amount,false);

        void Damage(float amount,bool underwater)
        {
            if(Dead || amount<=0)return;
            var c=Current;
            c.Rest=0;
            c.Hp=Mathf.Max(0,c.Hp-amount);
            Flash=underwater?.48f:Mathf.Clamp(amount/50,.3f,1);
            if(!underwater)
            {
                sound.Impact(Flash);
                marks.Hit(cast.IsJesse,Flash);
            }
            if(!Dead)return;
            Drowned=underwater;
            Elapsed=0;
            var menu=walk.menu;
            if(menu.Phone.Open)menu.Phone.Toggle();
            if(menu.Phone.Comms.State!=Mobile.Line.Idle)menu.Phone.Comms.HangUp(true);
            walk.Keys.Pocket();
            walk.Cash.Pocket();
            walk.Weapon.Show(false);
            Fee=Mathf.Min(200,Mathf.CeilToInt(menu.Ledger.For(cast.IsJesse).Cash*.1f));
            if(Fee>0)menu.Ledger.SpendCash(cast.IsJesse,Fee,"После гибели");
            Time.timeScale=.16f;
            sound.Death();
        }

        internal void DefeatGrade(float seconds)
        {
            float fade=Mathf.SmoothStep(0,1,seconds/.65f);
            color.saturation.value=Mathf.Lerp(saturation,-100,fade);
            vignette.intensity.value=Mathf.Lerp(darkness,.54f,fade);
        }

        internal bool DeathFrame(float dt)
        {
            Time.timeScale=.16f;
            Elapsed+=dt;
            DefeatGrade(Elapsed);
            if(Elapsed<4.1f)return false;
            color.saturation.value=saturation;
            vignette.intensity.value=darkness;
            Time.timeScale=1;
            Air=1;
            Flash=Elapsed=Current.Rest=Current.Relief=0;
            Current.Hp=Max;
            marks.Reset(cast.IsJesse);
            sound.Reset();
            return true;
        }

        public void Dispose()
        {
            if(Dead)Time.timeScale=1;
            sound.Dispose();
            marks.Dispose();
        }
    }
}
