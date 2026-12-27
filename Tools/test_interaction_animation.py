"""Contracts for the authored rig's new contacts, backed by actual Mesa geometry."""
from pathlib import Path
import math
import unittest
from test_driver_handset import meshes, ASSETS

class InteractionAnimation(unittest.TestCase):
    def test_traversal_has_negative_cases_and_one_authority(self):
        src=(ASSETS/'Game/WalkTraversal.cs').read_text('utf-8')
        survey=(ASSETS/'Game/TraversalSurvey.cs').read_text('utf-8')
        walk=(ASSETS/'Game/Walk.cs').read_text('utf-8')
        for s in ('TryBeginWorldTraversal','AdvanceWorldTraversal','Physics.CapsuleCast',
                  'TraversalSurvey.TryFind','body.Move','CancelWorldTraversal','TraversalSupportsValid',
                  'WorldTraversalActive','body.stepOffset=oldTraversalStep','ClearAdaptiveTraversalPose'):
            self.assertIn(s,src)
        for s in ('TopAt','LandingAt','CapsuleClear','SphereCastNonAlloc','RaycastNonAlloc','Classify'):
            self.assertIn(s,survey)
        self.assertIn('(jump || jumpGather>0f) && canLaunch',walk)
        self.assertNotIn('transform.position=',src)
        self.assertNotIn('body.enabled=false',src)
    def test_seating_uses_real_authored_proxy_and_cushion_not_proxy_top(self):
        src=(ASSETS/'Game/WalkFurniture.cs').read_text('utf-8')
        prefab=(ASSETS/'Resources/Landmarks/JesseHouse.prefab').read_text('utf-8')
        for p in ('COL_LivingSofa','COL_TowerChair','COL_NorthBedroomChair'):
            self.assertIn(p,prefab)
        for tag in ('TryRestAtFurniture','SeatHeight','Physics.OverlapSphereNonAlloc','body.Move',
                    'WorldSeatActive','FinishSeat','seatSurface'):
            self.assertIn(tag,src)
        self.assertNotIn('body.enabled=false',src)
    def test_driver_handle_is_on_real_door_mesh(self):
        source=(ASSETS/'Game/Mesa.cs').read_text('utf-8')
        self.assertIn('HandleWorld(bool inside)',source)
        # Contact lies inside the exterior pull's mesh bounding box in hinge space.
        world=(-.932,.945,.057)
        pts=[(x-.865,y,z+.926) for tag,verts in meshes(ASSETS/'Interface/Resources/NM/Mesa.abq')
             if tag=='Door__Pearl' for x,y,z in verts]
        self.assertGreater(len(pts),30)
        self.assertLess(min(math.dist(v,world) for v in pts),.065)

    def test_leaf_crossings_have_hand_target_and_real_sweep(self):
        car=(ASSETS/'Game/Car.cs').read_text('utf-8')
        self.assertIn('model.DoorSweepClear()',car)
        self.assertIn('ApplyCarHandle',car)
        passage=(ASSETS/'Game/Passage.cs').read_text('utf-8')
        self.assertIn('FindLatch',passage)
        self.assertIn('PullContact',passage)
        self.assertIn('motion.ReachTarget',passage)
        # Keep garage doors automatic; vehicle driver should not reach at them.
        self.assertNotIn('ReachTarget',(ASSETS/'Game/JesseGarageDoor.cs').read_text('utf-8'))

    def test_actual_phone_line_drives_call_gesture(self):
        phone=(ASSETS/'Interface/Handset.cs').read_text('utf-8')
        self.assertIn('actor.CallToEar',phone)
        self.assertIn('Mobile.Line.Talking',phone)
        pose=(ASSETS/'Actor/WalterInteractionPose.cs').read_text('utf-8')
        self.assertIn('FinishInteractionPose(bool seated)',pose)
        self.assertIn('Handset.SetLocalPositionAndRotation',pose)

if __name__ == '__main__': unittest.main()
