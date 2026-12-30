from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
GAME=ROOT/'Albuquerque/Assets/Game'

class PollosEntryContract(unittest.TestCase):
    def test_existing_world_factory_routes_to_playable_asset(self):
        source=(GAME/'CityBuildings.cs').read_text(encoding='utf-8-sig')
        body=source.split('void LosPollos(Vector3 centre)',1)[1].split('GameObject Site(',1)[0]
        self.assertIn('PollosSite.Install(root.transform,centre)',body)
        self.assertNotIn('Los Pollos restaurant',body,'old opaque solid cube cannot coexist with an accessible restaurant')
        self.assertNotIn('Sign(site,',body)

    def test_qa_is_opt_in(self):
        source=(GAME/'Probe.cs').read_text(encoding='utf-8-sig')
        self.assertIn('"-abqPollos"',source)
        self.assertIn('yield return PollosOnly()',source)

    def test_paved_extent_includes_rear_service_loop(self):
        source=(GAME/'CityBuildings.cs').read_text(encoding='utf-8-sig')
        self.assertTrue('const float LosPollosRear = 27.8f;' in source)
        self.assertTrue('-LosPollosDepth * .5f, LosPollosRear' in source)

    def test_world_anchor_is_not_relocated(self):
        source=(GAME/'CityBuildings.cs').read_text(encoding='utf-8-sig')
        self.assertIn('new(-12260f, 0, -11127.9f)',source)

if __name__=='__main__': unittest.main()