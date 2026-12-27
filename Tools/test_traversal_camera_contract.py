import pathlib, unittest
ROOT=pathlib.Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Game'
class TraversalCameraContract(unittest.TestCase):
    def test_vertical_follow_continues_through_recovery(self):
        walk=(ROOT/'Walk.cs').read_text('utf-8-sig');tr=(ROOT/'WalkTraversal.cs').read_text('utf-8-sig')
        self.assertIn('TraversalOrbitPivot(pivot,dt)',walk)
        self.assertNotIn('if(WorldTraversalActive)pivot.y=transform.position.y+traversalCameraHeight',walk)
        self.assertIn('Mathf.SmoothDamp(traversalOrbitY',tr)
        self.assertIn('traversalOrbitFollowing',tr)
        self.assertIn('ResetTraversalOrbit()',walk)
    def test_high_root_has_continuous_intermediate_slope(self):
        tr=(ROOT/'WalkTraversal.cs').read_text('utf-8-sig')
        self.assertIn('TraversalMonotoneLift',tr)
        self.assertNotIn('t<.26f?Segment(.13f,.26f',tr)
if __name__=='__main__':unittest.main()
