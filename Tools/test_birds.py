from pathlib import Path
import unittest, re, struct, wave, math
BASE=Path(__file__).resolve().parents[1]
G=BASE/'Albuquerque/Assets/Game/Wildlife'
R=BASE/'Albuquerque/Assets/Game/Resources/Wildlife'
class Birds(unittest.TestCase):
    def test_isolated_runtime(self):
        for file in ('BirdManager.cs','BirdActor.cs','BirdSpeciesProfile.cs','BirdPerch.cs'):
            self.assertTrue((G/file).is_file(),file)
    def test_editor_bake(self):
        self.assertTrue((BASE/'Albuquerque/Assets/Editor/BirdAssetBake.cs').is_file())
    def test_license_manifest(self):
        self.assertTrue((BASE/'SourceArt/Birds/Attribution.md').is_file())
    def test_baked_geometry(self):
        for species in ('AmericanCrow','RockPigeon'):
            for lod in (0,1):
                s=(R/f'{species}-LOD{lod}.asset').read_text(encoding='utf-8-sig')
                n=int(re.search(r'm_VertexCount: (\d+)',s)[1])
                data=bytes.fromhex(re.search(r'_typelessdata: ([0-9a-f]+)',s)[1])
                vertices=list(struct.iter_unpack('<10f',data[:n*40]))
                self.assertTrue(all(math.isfinite(x) for v in vertices for x in v),species)
                self.assertGreater(max(v[0] for v in vertices)-min(v[0] for v in vertices),.60)
                self.assertGreater(max(v[1] for v in vertices)-min(v[1] for v in vertices),.21)
                uv=struct.iter_unpack('<2f', data[n*40:n*48])
                self.assertTrue(all(0<=x<=1 for pair in uv for x in pair))
                skin=struct.iter_unpack('<4f4i',data[n*48:n*80])
                self.assertTrue(all(abs(sum(a[:4])-1)<1e-5 and all(0<=v<15 for v in a[4:]) for a in skin))
    def test_wav_palettes(self):
        for sp in ('AmericanCrow','RockPigeon'):
            for kind in ('Call','Flight','Launch','Landing'):
                for i in range(4):
                    f=R/f'{sp}-{kind}{i}.wav'
                    with wave.open(str(f),'rb') as w:
                        self.assertEqual(w.getnchannels(),1); self.assertEqual(w.getsampwidth(),2)
                        a=struct.unpack('<'+'h'*w.getnframes(),w.readframes(w.getnframes()))
                    self.assertEqual((a[0],a[-1]),(0,0)); self.assertLess(max(abs(v) for v in a),32767);self.assertGreater(max(abs(v) for v in a),4000)
if __name__=='__main__': unittest.main()

