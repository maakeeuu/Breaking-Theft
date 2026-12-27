using System;
using UnityEngine;

namespace ABQ
{
    internal enum TraversalKind
    {
        StepOver, LowVault, MediumVault, HighVault, Mantle, HighClimb, ExtendedClimb
    }

    // All points are world-space, in metres; Start and End are controller root
    // positions at the soles, not the capsule centre. No movement occurs here.
    internal struct TraversalCandidate
    {
        internal TraversalKind Kind;
        internal Collider Support, FaceCollider, LandingSupport, FootSupportCollider;
        internal Vector3 Start, End, Lip, Forward, FaceNormal, LeftPalm, RightPalm, FootSupport;
        internal bool Mount, HasLeftPalm, HasRightPalm, HasFootSupport;
        internal float Height, Depth, ApproachDistance;
    }

    internal static class TraversalSurvey
    {
        const float TopTolerance = .065f;
        const float MinimumUp = .78f;
        const float DepthStep = .055f;
        const float MaximumDepth = 2.40f;
        const float MaximumFloorDrop = .75f;
        // The survey runs only on a deliberate jump edge. Bounded reusable hit
        // buffers make it allocation free and reject overflow (never guess).
        static readonly RaycastHit[] hits = new RaycastHit[32];
        static readonly Collider[] overlaps = new Collider[32];
        static readonly float[] BodyLevels = {.065f,.145f,.24f,.36f,.51f,.68f,.84f,1f,1.14f,1.28f,1.40f};
        static readonly float[] LipInsets = {.012f,.026f,.048f,.078f,.12f,.18f,.24f};
        static readonly float[] GripSpans = {1f,.82f,.62f};
        static readonly float[] BraceDepths = {.045f,.095f,.155f};
        static readonly float[] BraceHeights = {.31f,.46f,.61f};
        static readonly string[] NonSupportNames = {"door", "gate", "glass", "window", "pane", "hatch", "windshield"};
        internal static bool DebugEnabled;

        // Relative thresholds are deliberately modest: character height alone
        // does not grant unlimited reach. The caller supplies rig+jump reach.
        internal static bool Classify(float height,float stature,float maxReach,out TraversalKind kind)
        {
            kind=TraversalKind.StepOver;
            if(!float.IsFinite(height) || !float.IsFinite(stature) || !float.IsFinite(maxReach) ||
               stature<=0 || maxReach<=0)return false;
            float relative=Mathf.Clamp(stature/1.80f,.88f,1.10f);
            if(height<.15f || height>Mathf.Min(maxReach,2.60f*relative)+.001f)return false;
            if(height<=.40f*relative)kind=TraversalKind.StepOver;
            else if(height<=.80f*relative)kind=TraversalKind.LowVault;
            else if(height<=1.20f*relative)kind=TraversalKind.MediumVault;
            else if(height<=1.60f*relative)kind=TraversalKind.HighVault;
            else if(height<=1.95f*relative)kind=TraversalKind.Mantle;
            else if(height<=2.30f*relative)kind=TraversalKind.HighClimb;
            else kind=TraversalKind.ExtendedClimb;
            return true;
        }

        // Distance measured from the actual capsule surface, so 0.35m means
        // the same at different actor radii. Sprint anticipation is bounded.
        internal static float DetectionDistance(float speed,float radius)
        {
            speed=float.IsFinite(speed)?Mathf.Max(0,speed):0;
            return Mathf.Max(.12f,radius)+Mathf.Clamp(.38f+speed*.16f,.38f,1.42f);
        }

        static bool Self(Collider c,CharacterController body)
            =>c==body || (body && c.transform.IsChildOf(body.transform));

        static bool StaticSupport(Collider c,CharacterController body)
        {
            // Layer 9 belongs exclusively to transform-driven Mesa, El Camino and RV hulls. They do not have RBs.
            if(!c || !c.enabled || c.isTrigger || c.gameObject.layer==9 || Self(c,body) || c.attachedRigidbody ||
               SaulOfficeDoor.Owns(c) || c.GetComponentInParent<JesseGarageDoor>() ||
               c.GetComponentInParent<JesseHousePane>() || c.GetComponentInParent<SaulOfficePane>())return false;
            // Not every old house hinge is a MonoBehaviour, and many window
            // panes are procedural colliders; inspect actual ancestry too.
            // Stop after five levels rather than labelling an entire district.
            var p=c.transform;
            for(int depth=0;p && depth<5;depth++,p=p.parent)
            {
                string name=p.name;
                foreach(string part in NonSupportNames)
                    if(name.IndexOf(part,StringComparison.OrdinalIgnoreCase)>=0)return false;
            }
            return true;
        }

        static void Trace(Vector3 a,Vector3 b,Color color)
        {
            if(DebugEnabled && Debug.isDebugBuild)Debug.DrawLine(a,b,color,.50f,false);
        }

        // First real obstruction, even if it is ineligible for traversal.
        // Never skip over a door, glass or moving obstacle to grab behind it.
        static bool Ray(Vector3 start,Vector3 direction,float distance,int mask,CharacterController body,
            out RaycastHit first,out bool saturated)
        {
            int n=Physics.RaycastNonAlloc(start,direction,hits,distance,mask,QueryTriggerInteraction.Ignore);
            saturated=n>=hits.Length;
            first=default;
            float min=float.PositiveInfinity;
            if(saturated)return false;
            for(int i=0;i<n;i++)
            {
                var h=hits[i]; if(!h.collider || Self(h.collider,body) || h.distance>=min)continue;
                min=h.distance;first=h;
            }
            Trace(start,first.collider?first.point:start+direction*distance,first.collider?Color.yellow:Color.gray);
            return first.collider;
        }
        static bool Sphere(Vector3 start,float radius,Vector3 direction,float distance,int mask,CharacterController body,
            out RaycastHit first,out bool saturated)
        {
            int n=Physics.SphereCastNonAlloc(start,radius,direction,hits,distance,mask,QueryTriggerInteraction.Ignore);
            saturated=n>=hits.Length;
            first=default;
            float min=float.PositiveInfinity;
            if(saturated)return false;
            for(int i=0;i<n;i++)
            {
                var h=hits[i];if(!h.collider || Self(h.collider,body) || h.distance>=min)continue;
                min=h.distance;first=h;
            }
            Trace(start,first.collider?first.point:start+direction*distance,first.collider?Color.magenta:Color.gray);
            return first.collider;
        }

        static bool FaceNormal(Vector3 normal,Vector3 direction,out Vector3 inward)
        {
            inward=-Vector3.ProjectOnPlane(normal,Vector3.up);
            if(Mathf.Abs(normal.y)>.39f || inward.sqrMagnitude<.50f)return false;
            inward.Normalize();
            return Vector3.Dot(inward,direction)>=.64f; // ~50 degrees
        }

        // A suspended ceiling, awning or isolated overhead slab is not a
        // climbing wall, even when its upper rim is reachable. A separate cap
        // on a genuine wall is fine: require real near-coplanar face samples
        // all the way down to the low obstacle band. A single missed 7cm
        // sample permits a small masonry joint, not an open hanging edge.
        static bool FaceHasLowerSupport(Vector3 feet,Vector3 plane,Vector3 inward,
            RaycastHit face,int mask,CharacterController body)
        {
            if(face.collider.bounds.min.y<=feet.y+.45f)return true;
            const float stride=.07f, tolerance=.13f;
            int misses=0;
            for(float y=face.point.y-stride;y>=feet.y+.38f;y-=stride)
            {
                Vector3 p=new Vector3(plane.x,y,plane.z);
                bool present=Ray(p-inward*tolerance,inward,tolerance*2f,mask,body,out var h,out var full);
                if(full)return false;
                if(present && StaticSupport(h.collider,body) &&
                   FaceNormal(h.normal,inward,out var n) &&
                   Vector3.Dot(n,inward)>.86f)
                {misses=0;continue;}
                if(++misses>=2)return false;
            }
            return misses==0;
        }
        static bool TopAt(Vector3 xz,float expected,int mask,CharacterController body,out RaycastHit hit)
        {
            Vector3 from=new Vector3(xz.x,expected+.19f,xz.z);
            return Ray(from,Vector3.down,.38f,mask,body,out hit,out _) &&
                StaticSupport(hit.collider,body) && hit.normal.y>=MinimumUp && Mathf.Abs(hit.point.y-expected)<=TopTolerance;
        }

        static bool LandingAt(Vector3 xz,float fromY,float minY,int mask,CharacterController body,out RaycastHit hit)
        {
            Vector3 start=new Vector3(xz.x,fromY,xz.z);
            return Ray(start,Vector3.down,Mathf.Max(.08f,fromY-minY),mask,body,out hit,out _) &&
                StaticSupport(hit.collider,body) && hit.normal.y>=MinimumUp;
        }

        // Reject ceilings, crowded endpoints and overlapping geometry by the
        // actual player capsule. Raised sole tolerance omits support contact,
        // not an arbitrary obstacle layer.
        internal static bool CapsuleClear(Vector3 feet,CharacterController body,int mask,float height=-1)
        {
            float radius=Mathf.Max(.065f,body.radius-Mathf.Min(.016f,body.skinWidth*.30f));
            float span=height>0?height:body.height;
            span=Mathf.Max(span,2*radius);
            Vector3 a=feet+Vector3.up*(radius+.038f);
            Vector3 b=feet+Vector3.up*(span-radius+.038f);
            int n=Physics.OverlapCapsuleNonAlloc(a,b,radius,overlaps,mask,QueryTriggerInteraction.Ignore);
            if(n>=overlaps.Length)return false;
            for(int i=0;i<n;i++)if(overlaps[i] && !Self(overlaps[i],body))return false;
            // A zero-length check plus actual path projection in the motor
            // complement the nonalloc overlap. The motor owns sweep/abort.
            Trace(a,b,Color.cyan);
            return true;
        }

        static bool AdjacentToFace(RaycastHit top,RaycastHit hit)
        {
            if(top.collider==hit.collider)return true;
            // Roof/slab and wall frequently are separate static meshes.
            // A real top point must still be physically contiguous with face.
            Bounds b=hit.collider.bounds;
            b.Expand(.18f);
            return b.Contains(top.point);
        }

        static bool GripAt(Vector3 lip,Vector3 fwd,Vector3 offset,float depth,float expected,
            Collider support,int mask,CharacterController body,out RaycastHit hit)
        {
            // Search near the actual ledge, then slightly deeper if a rounded
            // cap has no sufficiently horizontal face at the first contact.
            float inset=Mathf.Clamp(depth*.34f,.012f,.105f);
            if(TopAt(lip+fwd*inset+offset,expected,mask,body,out hit) && hit.collider==support)return true;
            inset=Mathf.Clamp(depth*.68f,.018f,.15f);
            return TopAt(lip+fwd*inset+offset,expected,mask,body,out hit) && hit.collider==support;
        }

        static bool FootBrace(Vector3 lip,Vector3 fwd,Vector3 right,float height,int mask,CharacterController body,out RaycastHit contact)
        {
            contact=default;
            // Only a geometrically real ledge under a shoe is a fixed foot
            // support. A featureless vertical wall permits no planted-foot
            // phase; optional visual bracing can still follow the face.
            foreach(float fraction in BraceHeights)
            foreach(float depth in BraceDepths)
            {
                Vector3 p=lip-fwd*depth-right*.12f;
                float above=lip.y-height+height*fraction+.12f;
                float below=above-.22f;
                if(LandingAt(p,above,below,mask,body,out contact) &&
                   contact.point.y>lip.y-height+.16f && contact.point.y<lip.y-.32f)return true;
            }
            return false;
        }

        static bool FindFace(Vector3 feet,Vector3 direction,float distance,float stature,float maxReach,int mask,
            CharacterController body,out RaycastHit selected,out Vector3 inward,out string reason)
        {
            selected=default;inward=default;reason="no face";
            float nearest=float.PositiveInfinity;
            float minBlocked=float.PositiveInfinity;
            bool saturated=false;
            foreach(float fraction in BodyLevels)
            {
                float y=stature*fraction;
                if(y>maxReach+.055f)continue;
                Vector3 from=feet+Vector3.up*y;
                if(!Ray(from,direction,distance,mask,body,out var h,out var full))
                {saturated|=full;continue;}
                if(!FaceNormal(h.normal,direction,out var normal) || !StaticSupport(h.collider,body))
                {
                    minBlocked=Mathf.Min(minBlocked,h.distance);
                    continue;
                }
                // Prefer the nearest actual vertical face, and on the same
                // plane choose the higher sample to avoid a curb below a wall.
                if(h.distance<nearest-.045f ||
                   Mathf.Abs(h.distance-nearest)<=.045f && (!selected.collider || h.point.y>selected.point.y))
                {
                    nearest=h.distance;selected=h;inward=normal;
                }
            }
            if(saturated){reason="face query overflow";return false;}
            // A small sphere catches a thin off-centre vertical member only
            // when the central rays missed. Confirm its normal/real contact.
            if(!selected.collider && float.IsPositiveInfinity(minBlocked))
            {
                foreach(float fraction in BodyLevels)
                {
                    float y=stature*fraction;if(y>maxReach)continue;
                    float radius=Mathf.Min(.10f,body.radius*.38f);
                    if(!Sphere(feet+Vector3.up*y,radius,direction,distance,mask,body,out var h,out var full))
                    {if(full){reason="sphere query overflow";return false;}continue;}
                    if(!StaticSupport(h.collider,body) || !FaceNormal(h.normal,direction,out var normal))
                    {reason="blocked face";return false;}
                    Vector3 horizontal=Vector3.ProjectOnPlane(h.point-feet,Vector3.up);
                    if(horizontal.sqrMagnitude<.0004f)continue;
                    if(!Ray(feet+Vector3.up*(h.point.y-feet.y),horizontal.normalized,horizontal.magnitude+.04f,
                        mask,body,out var exact,out _) || exact.collider!=h.collider ||
                        !FaceNormal(exact.normal,direction,out normal))continue;
                    selected=exact;inward=normal;nearest=exact.distance;break;
                }
            }
            if(!selected.collider){reason=float.IsPositiveInfinity(minBlocked)?"no face":"blocked face";return false;}
            if(minBlocked<nearest-.035f){reason="foreground obstruction";return false;}
            return true;
        }

        internal static bool TryFind(Vector3 feet,Vector3 desired,Vector3 facing,float speed,
            CharacterController body,float maxReach,int worldMask,out TraversalCandidate candidate,out string reason)
        {
            candidate=default;reason="invalid controller";
            if(!body || !body.enabled || body.radius<=0 || body.height<=0 || worldMask==0 ||
                !float.IsFinite(maxReach) || maxReach<.15f || !float.IsFinite(feet.x) ||
                !float.IsFinite(feet.y) || !float.IsFinite(feet.z))return false;
            Vector3 direction=Vector3.ProjectOnPlane(desired,Vector3.up);
            Vector3 look=Vector3.ProjectOnPlane(facing,Vector3.up);
            if(look.sqrMagnitude<.01f){reason="invalid facing";return false;}
            look.Normalize();
            if(direction.sqrMagnitude<.025f)direction=look;
            direction.Normalize();
            if(Vector3.Dot(direction,look)<.66f){reason="approach angle";return false;}
            float distance=DetectionDistance(speed,body.radius);
            float reach=Mathf.Min(maxReach,2.60f*Mathf.Clamp(body.height/1.80f,.88f,1.10f));
            if(!FindFace(feet,direction,distance,body.height,reach,worldMask,body,out var face,out var forward,out reason))return false;
            if(Vector3.Dot(forward,look)<.62f){reason="face angle";return false;}
            Vector3 plane=new Vector3(face.point.x,feet.y,face.point.z);
            float front=Vector3.Dot(plane-feet,forward);
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            if(front<.06f || front>distance+.03f ||
               Mathf.Abs(Vector3.Dot(plane-feet,right))>distance*.70f+.055f)
            {reason="face alignment";return false;}

            if(!FaceHasLowerSupport(feet,plane,forward,face,worldMask,body))
            {reason="unsupported overhanging face";return false;}

            // Probe just inside the actual front plane. The ray is from ABOVE
            // the maximum safe grip, so a taller wall cannot masquerade as
            // an ankle obstacle. Require a real upward hit near its face.
            RaycastHit top=default;bool found=false;
            foreach(float inset in LipInsets)
            {
                Vector3 pos=plane+forward*inset+Vector3.up*(reach+.13f);
                if(!Ray(pos,Vector3.down,reach+.20f,worldMask,body,out var h,out var overflow))
                {if(overflow){reason="top query overflow";return false;}continue;}
                if(!StaticSupport(h.collider,body) || h.normal.y<MinimumUp ||
                    h.point.y<face.point.y-.06f || !AdjacentToFace(h,face))continue;
                // Refuse to skip a cap that is out of human reach.
                if(h.point.y-feet.y>reach+.001f){reason="unreachable";return false;}
                if(h.point.y-feet.y<.15f)continue;
                if(h.collider==face.collider || h.point.y<=face.collider.bounds.max.y+.09f)
                {top=h;found=true;break;}
            }
            if(!found){reason="no reachable upper edge";return false;}
            float height=top.point.y-feet.y;
            if(!Classify(height,body.height,maxReach,out var kind)){reason="unreachable";return false;}
            Vector3 lip=new Vector3(plane.x,top.point.y,plane.z);
            Trace(lip,lip+Vector3.up*.20f,Color.green);

            // March along the actual upper surface and refine the first gap
            // to millimetre-scale. For a broad platform measure a bounded
            // depth of 2.4 m; there is no need to survey a whole roof.
            float lo=Mathf.Max(.009f,Vector3.Dot(top.point-lip,forward)),hi=lo;
            for(float d=lo+DepthStep;d<=MaximumDepth+DepthStep;d+=DepthStep)
            {
                float sample=Mathf.Min(d,MaximumDepth);
                if(!TopAt(lip+forward*sample,lip.y,worldMask,body,out _)){hi=sample;break;}
                lo=sample;hi=sample;
                if(sample>=MaximumDepth)break;
            }
            if(hi>lo+.0001f)
            {
                for(int i=0;i<7;i++)
                {
                    float m=(lo+hi)*.5f;
                    if(TopAt(lip+forward*m,lip.y,worldMask,body,out _))lo=m;
                    else hi=m;
                }
            }
            float depth=Mathf.Clamp(lo,.01f,MaximumDepth);
            bool mount=depth>=2*body.radius+.15f;
            Vector3 targetXZ=lip+forward*(mount?body.radius+.12f:depth+body.radius+.19f);
            float minimumY=mount?lip.y-.12f:feet.y-MaximumFloorDrop;
            if(!LandingAt(targetXZ,lip.y+.22f,minimumY,worldMask,body,out var floor))
            {reason="no landing surface";return false;}
            if(mount && Mathf.Abs(floor.point.y-lip.y)>.10f ||
               !mount && floor.point.y>=lip.y-.105f ||
               floor.point.y<feet.y-MaximumFloorDrop)
            {reason="unsafe landing height";return false;}
            Vector3 end=floor.point+Vector3.up*.018f;
            float side=body.radius*.64f;
            if(!TopAt(end-right*side,floor.point.y,worldMask,body,out _) ||
               !TopAt(end+right*side,floor.point.y,worldMask,body,out _) ||
               !TopAt(end+forward*.12f,floor.point.y,worldMask,body,out _) ||
               !TopAt(end-forward*.12f,floor.point.y,worldMask,body,out _))
            {reason="insufficient sole support";return false;}
            if(!CapsuleClear(end,body,worldMask)){reason="occupied landing";return false;}
            // Both the closest top and the far side must fit the body. The
            // actual rooted path still needs continuous swept validation.
            // The crest test is slightly raised, including very thin rails.
            Vector3 crest=lip+forward*Mathf.Min(depth*.5f,body.radius+.09f)+Vector3.up*.09f;
            if(!CapsuleClear(crest,body,worldMask,Mathf.Max(body.radius*2+.02f,body.height*.78f)))
            {reason="overhead obstruction";return false;}

            bool left=false,rightHand=false;RaycastHit leftHit=default,rightHit=default;
            float gripSpan=Mathf.Clamp(body.radius*.75f,.17f,.235f);
            foreach(float scale in GripSpans)
            {
                if(!left && GripAt(lip,forward,-right*gripSpan*scale,depth,lip.y,top.collider,worldMask,body,out var a))
                {left=true;leftHit=a;}
                if(!rightHand && GripAt(lip,forward,right*gripSpan*scale,depth,lip.y,top.collider,worldMask,body,out var b))
                {rightHand=true;rightHit=b;}
                if(left && rightHand)break;
            }
            // One or two actual supports are permitted by different low/
            // medium motions; high and extended require bilateral handholds.
            if(kind!=TraversalKind.StepOver && !left && !rightHand)
            {reason="no real handhold";return false;}
            if((int)kind>=(int)TraversalKind.HighVault &&
               (!left || !rightHand || (leftHit.point-rightHit.point).sqrMagnitude<.20f*.20f))
            {reason="no two-hand edge";return false;}
            if(left)Trace(leftHit.point,leftHit.point+Vector3.up*.13f,Color.blue);
            if(rightHand)Trace(rightHit.point,rightHit.point+Vector3.up*.13f,Color.cyan);
            RaycastHit brace=default;
            bool hasFoot=(int)kind>=(int)TraversalKind.Mantle && FootBrace(lip,forward,right,height,worldMask,body,out brace);
            candidate=new TraversalCandidate{
                Kind=kind,Start=feet,End=end,Lip=lip,Forward=forward,FaceNormal=-forward,
                Support=top.collider,FaceCollider=face.collider,LandingSupport=floor.collider,
                Mount=mount,Height=height,Depth=depth,
                ApproachDistance=Mathf.Max(0,front-body.radius-.065f),
                HasLeftPalm=left,LeftPalm=left?leftHit.point:Vector3.zero,
                HasRightPalm=rightHand,RightPalm=rightHand?rightHit.point:Vector3.zero,
                HasFootSupport=hasFoot,FootSupport=hasFoot?brace.point:Vector3.zero,
                FootSupportCollider=hasFoot?brace.collider:null
            };
            Trace(feet,end,Color.green);
            reason="ok";
            return true;
        }
    }
}
