using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // In-hand money is still part of the holder's cash. Only release into
    // the world debits it. A pickup credits the hero who actually reaches it.
    internal sealed partial class CashCarry : System.IDisposable
    {
        sealed class Bundle
        {
            internal Transform Model;
            internal int Value;
        }

        readonly Walk walk;
        readonly WalterMotion pose;
        readonly Cast cast;
        readonly Transform actor;
        readonly Finances money;
        readonly CashArt art;
        readonly List<Bundle> loose=new();
        static readonly Vector3 Grip=new(-.038f,.004f,0);
        static readonly Vector3[] corners=
        {
            new(-.078f,0,-.033f),new(.078f,0,-.033f),new(.078f,0,.033f),new(-.078f,0,.033f)
        };
        Bundle held, nearby, falling, marked;
        internal bool ShowMarker => !Busy && (CanPlace || marked!=null);
        bool owner, picking, released;
        float phase, fallTime, duration;
        Vector3 destination, origin;
        Quaternion orientation, fromRotation;

        internal bool InHand => held!=null;
        internal bool Busy { get; private set; }
        internal bool CanTake => nearby!=null && !Busy;
        internal bool CanPlace { get; private set; }
        internal int Amount => held?.Value ?? nearby?.Value ?? 0;
        internal int LooseCount => loose.Count;
        internal Texture2D Icon => art.WalletIcon;
        internal Transform MakeBillVisual()=>art.Create(1);

        // A cutscene prop uses the same mesh and print, without changing either wallet.
        internal Transform CreateDisplayBundle(int amount) => art.Create(amount);
        internal Vector3 Marker => walk.view.WorldToViewportPoint(
            (InHand?destination:marked.Model.position)+Vector3.up*.067f);

        internal CashCarry(Walk walk,WalterMotion pose,Finances money)
        {
            this.walk=walk;
            this.pose=pose;
            this.money=money;
            cast=walk.GetComponent<Cast>();
            actor=walk.transform;
            art=new CashArt(walk.Keys.Model);
        }

        internal bool TakeOut(int amount)
        {
            if(Busy || amount<1 || amount>money.For(cast.IsJesse).Cash)return false;
            walk.Keys.Pocket();
            walk.menu.Wheel.FreeHand();
            walk.Weapon.Show(false);
            Pocket();
            owner=cast.IsJesse;
            nearby=marked=null;
            held=new Bundle{Model=art.Create(amount),Value=amount};
            held.Model.gameObject.SetActive(false);
            pose.HasCash=true;
            return true;
        }

        internal void Pocket()
        {
            if(!InHand || Busy)return;
            Object.Destroy(held.Model.gameObject);
            held=null;
            pose.HasCash=CanPlace=false;
        }

        internal bool Clear(Vector3 point)
        {
            foreach(var b in loose)
                if((point-b.Model.position).sqrMagnitude<.18f*.18f)return false;
            return falling==null || (point-destination).sqrMagnitude>=.18f*.18f;
        }

        bool Spot(Vector3 sample,bool floor)
        {
            if(!walk.Keys.Support(sample,orientation,Vector3.zero,corners,floor,out var hit))return false;
            if(!Clear(hit.point) || walk.Keys.NearRing(hit.point))return false;
            destination=hit.point+Vector3.up*.002f;
            return true;
        }

        bool FindSurface(bool floor)
        {
            Vector3 forward=Vector3.ProjectOnPlane(walk.view.transform.forward,Vector3.up).normalized;
            orientation=Quaternion.LookRotation(forward);
            Vector3 start=actor.position;
            if(floor)
            {
                var right=actor.right*.21f;
                start+=actor.forward*.16f;
                return Spot(start+right,true) || Spot(start,true) || Spot(start-right,true);
            }
            Vector3 side=orientation*Vector3.right*.18f;
            foreach(float reach in reaches)
            {
                var point=start+forward*reach;
                if(Spot(point,false) || Spot(point+side,false) || Spot(point-side,false))return true;
            }
            return false;
        }
        static readonly float[] reaches={.57f,.72f,.41f};

        // Use the nearest reachable item. The keys get priority on a tie.
        void LookForBundle()
        {
            if(loose.Count==0)return;
            float best=walk.Keys.PickupDistance, closest=2.65f*2.65f;
            var eye=walk.view.transform;
            var actorPosition=actor.position;
            foreach(var b in loose)
            {
                var p=b.Model.position;
                float distance=(p-actorPosition).sqrMagnitude;
                // Pickup and the distant visual marker have independent minima.
                // A visible but unreachable bundle must not hide a reachable one.
                if(distance<best && distance<=2.5f && walk.Keys.Reachable(p))
                {
                    best=distance;
                    nearby=b;
                    continue;
                }
                if(distance<closest && !Physics.Linecast(eye.position,p+Vector3.up*.03f,1<<Revolver.TargetLayer,
                    QueryTriggerInteraction.Ignore))
                {
                    marked=b;
                    closest=distance;
                }
            }
            if(nearby!=null)marked=nearby;
        }

        internal bool Interact()
        {
            if(Busy || !(CanTake || CanPlace))return false;
            picking=CanTake;
            if(picking)
            {
                destination=nearby.Model.position;
                orientation=nearby.Model.rotation;
                walk.menu.Wheel.FreeHand();
                walk.Weapon.Show(false);
            }
            pose.KeyTarget=destination+orientation*Grip;
            Busy=true;
            CanPlace=released=false;
            phase=0;
            return true;
        }

        internal bool Drop()
        {
            if(!InHand || Busy || falling!=null || !FindSurface(true))return false;
            if(!money.SpendCash(owner,held.Value,"Уронено"))return false;
            falling=held;
            origin=held.Model.position;
            fromRotation=held.Model.rotation;
            duration=Mathf.Sqrt(Mathf.Max(.01f,2*(origin.y-destination.y)/9.81f));
            fallTime=0;
            held=null;
            pose.HasCash=CanPlace=false;
            return true;
        }

        void Fall(float dt)
        {
            float t=Mathf.Clamp01((fallTime+=dt)/duration);
            var position=Vector3.Lerp(origin,destination,t);
            position.y=Mathf.Lerp(origin.y,destination.y,t*t);
            var rotation=Quaternion.Slerp(fromRotation,orientation,Mathf.SmoothStep(0,1,t));
            falling.Model.SetPositionAndRotation(position,rotation);
            if(t<1)return;
            loose.Add(falling);
            falling=null;
        }

        // Once released, the bundle belongs to the world, not the walking state.
        internal void AdvanceWorld(float dt)
        {
            if(dt>0 && falling!=null)Fall(dt);
        }

        internal void Advance(float dt,bool free,bool edges=true)
        {
            if(!Busy)
            {
                nearby=marked=null;
                CanPlace=false;
                if(!free || cast.IsJesse!=owner || walk.menu.Wheel.Equipped)Pocket();
                if(!free || falling!=null)return;
                if(InHand)CanPlace=FindSurface(false);
                else LookForBundle();
                if(Probe.Active || !edges)return;
                if(Input.GetKeyDown(KeyCode.F))Interact();
                else if(Input.GetKeyDown(KeyCode.G))Drop();
                else if(Input.GetKeyDown(KeyCode.R))Pocket();
            }
            if(!Busy)return;
            phase=Mathf.MoveTowards(phase,1,dt/.75f);
            var face=destination-actor.position;
            face.y=0;
            if(face.sqrMagnitude>.0001f)
                actor.rotation=Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(face),dt*740);
            pose.KeyReach=Mathf.SmoothStep(0,1,1-Mathf.Abs(phase*2-1));
        }

        internal void AfterPose()
        {
            if(InHand)
            {
                if(!held.Model.gameObject.activeSelf)held.Model.gameObject.SetActive(true);
                var turn=actor.rotation*Quaternion.Euler(12,13,-75);
                var pos=pose.KeyAnchor-turn*Grip;
                float reach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1,pose.KeyReach));
                held.Model.SetPositionAndRotation(Vector3.Lerp(pos,destination,reach),
                    Quaternion.Slerp(turn,orientation,reach));
            }
            if(!Busy)return;
            if(!released && phase>=.5f)
            {
                released=true;
                if(picking)
                {
                    if(money.AddCash(cast.IsJesse,nearby.Value,"Подобрано"))
                    {
                        loose.Remove(nearby);
                        Object.Destroy(nearby.Model.gameObject);
                    }
                    nearby=marked=null;
                }
                else if(money.SpendCash(owner,held.Value,"Оставлено на месте"))
                {
                    held.Model.SetPositionAndRotation(destination,orientation);
                    loose.Add(held);
                    held=null;
                    pose.HasCash=false;
                }
            }
            if(phase<1)return;
            pose.KeyReach=0;
            Busy=false;
        }

        public void Dispose()
        {
            // Scene teardown may destroy a world bundle before its owner.
            // Transform uses Unity's destroyed-object (fake-null) check.
            foreach(var b in loose)if(b!=null && b.Model)Object.Destroy(b.Model.gameObject);
            if(held!=null && held.Model)Object.Destroy(held.Model.gameObject);
            if(falling!=null && falling.Model)Object.Destroy(falling.Model.gameObject);
            art.Dispose();
        }
    }
}
