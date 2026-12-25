"""Offline regression guards for editor import settings; real Unity import is still required."""
from pathlib import Path
import re
import unittest

ASSETS = Path(__file__).resolve().parents[1] / 'Albuquerque/Assets'


class AssetImportRegressions(unittest.TestCase):
    def test_carwash_palette_preserves_cpu_pixels_until_png_encoding(self):
        src = (ASSETS/'Editor/CarWashMaterialPalette.cs').read_text(encoding='utf-8-sig')
        body = src.split('static Texture2D Texture(', 1)[1].split('static int StableHash', 1)[0]
        encode = body.index('image.EncodeToPNG()')
        before = body[:encode]
        self.assertNotRegex(before, r'image\.Apply\s*\(\s*[^,]+,\s*true\s*\)',
                            'EncodeToPNG requires readable CPU texture pixels')
        self.assertIn('image.SetPixels32(pixels)', before)

    def test_saul_transparent_prints_keep_source_alpha_after_generic_postprocessor(self):
        src = (ASSETS/'Editor/SaulOfficeImporter.cs').read_text(encoding='utf-8-sig')
        generic = (ASSETS/'Editor/HouseImporter.cs').read_text(encoding='utf-8-sig')
        order = re.search(r'override\s+int\s+GetPostprocessOrder\(\)\s*=>\s*(\d+)', src)
        self.assertIsNotNone(order, 'landmark importer must execute after ArtDefaults')
        self.assertGreater(int(order.group(1)), 0)
        self.assertIn('t.alphaSource=TextureImporterAlphaSource.None', generic)
        names = ('SG_WindowLettering.png', 'SG_WindowOpen.png', 'SG_WindowDoorLettering.png')
        for name in names:
            self.assertIn('"'+name+'"', src)
            meta = (ASSETS/'Art/SaulOffice/Textures'/f'{name}.meta').read_text(encoding='utf-8-sig')
            self.assertRegex(meta, r'(?m)^\s*alphaUsage:\s*1\s*$', name)
            self.assertRegex(meta, r'(?m)^\s*alphaIsTransparency:\s*1\s*$', name)
        self.assertRegex(src, r'if\s*\(windowPrint\)\s*tex\.alphaSource\s*=\s*TextureImporterAlphaSource\.FromInput')

    def test_asset_metadata_has_exact_unique_32_hex_guids(self):
        seen={}
        for p in ASSETS.rglob('*.meta'):
            text=p.read_text(encoding='utf-8-sig')
            m=re.search(r'^guid:\s*([^\s]+)',text,re.M)
            self.assertTrue(m and re.fullmatch(r'[0-9a-f]{32}',m[1]), str(p.relative_to(ASSETS)))
            guid=m[1]
            self.assertNotIn(guid,seen,f'duplicate GUID {guid} in {p} and {seen.get(guid)}')
            seen[guid]=p
