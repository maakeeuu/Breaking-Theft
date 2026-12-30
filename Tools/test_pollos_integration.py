"""Independent offline contract for the shipped Los Pollos prefab; a real playthrough is still necessary."""
import pathlib
import re
import unittest

ROOT=pathlib.Path(__file__).resolve().parents[1]
ASSETS=ROOT/'Albuquerque/Assets'

def text(path):
    return path.read_text(encoding="utf-8-sig")

def guid(path):
    return re.search(r'^guid: (\w+)$',text(pathlib.Path(str(path)+'.meta')),re.M).group(1)

class PollosIntegration(unittest.TestCase):
    def setUp(self):
        path=ASSETS/'Resources/Landmarks/LosPollos.prefab'
        self.assertTrue(path.exists(),'Missing baked Los Pollos restaurant')
        self.prefab=text(path)

    def test_articulated_doors_and_independent_glass(self):
        self.assertEqual(self.prefab.count('guid: '+guid(ASSETS/'Game/SaulOfficeDoor.cs')),5)
        self.assertEqual(self.prefab.count('guid: '+guid(ASSETS/'Game/SaulOfficePane.cs')),20)
        self.assertIn('DOOR_BOHENTRY',self.prefab)
        for key in ('glass','movement','query'):
            ids=re.findall('^  '+key+r': \{fileID: (-?\d+)\}',self.prefab,re.M)
            self.assertEqual(len(ids),20,key+' reference missing')
            self.assertEqual(len(ids),len(set(ids)),key+' reference shared across panes')
            self.assertNotIn('0',ids)

    def test_listener_seats_and_app_does_not_forge_ground(self):
        self.assertEqual(self.prefab.count('guid: '+guid(ASSETS/'Game/PollosSeat.cs')),22)
        self.assertEqual(self.prefab.count('guid: '+guid(ASSETS/'Game/PollosAmbience.cs')),1)
        self.assertIn('m_Name: Anchors',self.prefab)
        self.assertFalse(re.search(r'm_Name: COLM?_.*(?:ASPHALT|Asphalt|asphalt)',self.prefab),
                         'An asphalt collider overlapping the terrain creates a controller seam')
        city=text(ASSETS/'Game/CityBuildings.cs')
        self.assertIn('PollosSite.Install(',city)
        self.assertNotIn('Block(site, "Los Pollos restaurant"',city)

    def test_sign_art_drives_emission(self):
        for name in ('LP_EXT_PrintSignFace','LP_EXT_PrintPylonTop','LP_EXT_PrintPylonLower'):
            mat=text(ASSETS/'Art/LosPollos/Baked/Materials'/(name+'.mat'))
            ids=[]
            for prop in ('_BaseColorMap','_EmissiveColorMap'):
                m=re.search(r'- '+prop+r':\s+m_Texture: \{fileID: 2800000, guid: (\w+)',mat)
                self.assertIsNotNone(m,msg=name+': '+prop+' is not bound to artwork')
                ids.append(m.group(1))
            self.assertEqual(*ids)

if __name__=='__main__':
    unittest.main()
