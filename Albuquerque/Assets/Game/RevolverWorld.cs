using UnityEngine;

namespace ABQ
{
    // One session item, never a cloned pickup. Its ground representation is the same
    // object as the hand prop; none of its meshes are added to the movement colliders.
    public sealed partial class Revolver
    {
        enum Location { Walter, Jesse, Falling, Resting, Mesa, Camino }
        Location location = Location.Walter;
        Cast ownerCast;
        Transform[] nodes;
        int[] handLayers;
        MeshFilter[] pieces;
        Vector3 from, landing, stowedPosition;
        Quaternion startAngle, endAngle, stowedRotation;
        float fallTime, fallDuration, blockedUntil;
        int interactionFrame = -1;
        bool InWorld => location is Location.Falling or Location.Resting or Location.Mesa or Location.Camino;
        internal bool CanTake { get; private set; }
        internal Vector3 Marker => walk.view.WorldToViewportPoint(model.transform.position+Vector3.up*.085f);
        internal bool DropBlocked => blockedUntil > Time.time;
        internal bool OwnedBy(bool jesse) => location == (jesse ? Location.Jesse : Location.Walter);

        void BindWorldItem()
        {
            ownerCast = walk.GetComponent<Cast>();
            nodes = model.GetComponentsInChildren<Transform>(true);
            handLayers = new int[nodes.Length];
            for (int i=0;i<nodes.Length;i++) handLayers[i] = nodes[i].gameObject.layer;
            pieces = model.GetComponentsInChildren<MeshFilter>(true);
        }

        void SetGroundLayers(bool loose)
        {
            for (int i=0;i<nodes.Length;i++) nodes[i].gameObject.layer = loose ? 0 : handLayers[i];
        }

        // Test a floor patch before releasing. Archived rooms use their surveyed
        // colliders; new exterior terrain can instead provide a static walkable mesh.
        bool GroundSample(Vector3 point, out RaycastHit hit)
        {
            var start=point+Vector3.up*.29f;
            if(Physics.Raycast(start,Vector3.down,out hit,.67f,Mask,QueryTriggerInteraction.Ignore))
                return hit.normal.y>=.94f && FixedSurface(hit.collider) &&
                    !hit.collider.name.EndsWith("YWater",System.StringComparison.Ordinal);
            return HousePlan.Outside(point.x,point.z) &&
                Physics.Raycast(start,Vector3.down,out hit,.67f,(1<<0)|(1<<9),QueryTriggerInteraction.Ignore) &&
                hit.normal.y>=.94f && !hit.collider.attachedRigidbody && !hit.transform.IsChildOf(walk.transform);
        }

        bool LandingAt(Vector3 point)
        {
            if(!GroundSample(point,out var hit) || !walk.Keys.Reachable(hit.point) ||
                walk.Keys.NearRing(hit.point) || !walk.Cash.Clear(hit.point)) return false;
            var forward = Vector3.ProjectOnPlane(walk.transform.forward, hit.normal).normalized;
            var along=Quaternion.LookRotation(forward,hit.normal);
            // Reject narrow ledges instead of allowing part of the item to float.
            for(int i=0;i<4;i++)
            {
                var corner=point+along*new Vector3((i&1)==0?-.060f:.060f,0,(i&2)==0?-.085f:.085f);
                if(!GroundSample(corner,out var foot) || Mathf.Abs(Vector3.Dot(foot.point-hit.point,hit.normal))>.025f)
                    return false;
            }
            endAngle = along * Quaternion.Euler(0,0,90);
            // Rest the lowest transformed mesh bound on the plane, not the prefab pivot.
            float lowest=float.PositiveInfinity;
            foreach(var piece in pieces)
            {
                if(!piece.sharedMesh)continue;
                var b=piece.sharedMesh.bounds;
                for(int i=0;i<8;i++)
                {
                    var v=new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);
                    var local=model.transform.InverseTransformPoint(piece.transform.TransformPoint(v));
                    lowest=Mathf.Min(lowest,Vector3.Dot(endAngle*local,hit.normal));
                }
            }
            if(float.IsPositiveInfinity(lowest))return false;
            landing=hit.point+hit.normal*(.002f-lowest);
            // Do not animate the prop from an outstretched hand through a wall
            // or off the far side of the furniture in front of the actor.
            return !Physics.Linecast(model.transform.position,landing+hit.normal*.035f,Mask,QueryTriggerInteraction.Ignore);
        }

        bool BeginDrop()
        {
            var actor=walk.transform;
            var point=actor.position+actor.forward*.42f;
            if(!LandingAt(point+actor.right*.16f) && !LandingAt(point) &&
               !LandingAt(point-actor.right*.16f) && !LandingAt(actor.position+actor.right*.25f))
            {
                blockedUntil=Time.time+1.6f;
                return false;
            }
            // Cancel pending shots/reload before detaching, even on a simultaneous click.
            stowedPosition=model.transform.localPosition;
            stowedRotation=model.transform.localRotation;
            from=model.transform.position;
            startAngle=model.transform.rotation;
            Show(false);
            pose.Revolver=null;
            location=Location.Falling;
            model.transform.SetParent(null,true);
            SetGroundLayers(true);
            model.SetActive(true);
            fallTime=0;
            fallDuration=Mathf.Clamp(Mathf.Sqrt(2*Mathf.Max(.015f,from.y-landing.y)/9.81f),.13f,.64f);
            blockedUntil=0;
            walk.menu.Wheel.SyncWeapon(false);
            return true;
        }

        internal void AdvanceDrop(float dt)
        {
            CanTake=false;
            if(location!=Location.Falling || dt<=0)return;
            float t=Mathf.Clamp01((fallTime+=dt)/fallDuration);
            var position=Vector3.Lerp(from,landing,t);
            position.y=Mathf.Lerp(from.y,landing.y,t*t);
            model.transform.SetPositionAndRotation(position,Quaternion.Slerp(startAngle,endAngle,Mathf.SmoothStep(0,1,t)));
            if(t>=1f)location=Location.Resting;
        }

        internal void WorldInput(bool available,bool drop,bool take)
        {
            if(!available)return;
            if(location==Location.Resting)
            {
                CanTake=!walk.Keys.CanTake && !walk.Cash.CanTake && walk.Keys.Reachable(model.transform.position);
                if(!CanTake || !take)return;
                interactionFrame=Time.frameCount;
                location=ownerCast.IsJesse?Location.Jesse:Location.Walter;
                model.SetActive(false);
                model.transform.SetParent(pose.transform,false);
                model.transform.SetLocalPositionAndRotation(stowedPosition,stowedRotation);
                SetGroundLayers(false);
                pose.Revolver=model.transform;
                walk.menu.Wheel.SyncWeapon(true);
                Show(true); // Drive poses this same instance on its new owner's wrist this frame.
                CanTake=false;
            }
            else if(drop && Drawn && OwnedBy(ownerCast.IsJesse))
            {
                interactionFrame=Time.frameCount;
                queued=false;
                BeginDrop();
            }
        }
    }
}
