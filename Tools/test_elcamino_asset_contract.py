"""El Camino asset package validation, without launching Unity or Blender."""
import importlib
import json
from pathlib import Path
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]
TOOLS=ROOT/'Tools'
EDITOR=ROOT/'Albuquerque/Assets/Editor'
FBX=b'Kaydara FBX Binary  \x00\x1a\x00'


class ElCaminoAssetContract(unittest.TestCase):
    def package(self, root, *, duplicate=False, escape=False, invalid_geometry=False, stale_geometry=False):
        stager=self.stager()
        for name in ('Body','Details'):
            part=root/name
            (part/'Textures').mkdir(parents=True)
            (part/f'{name}.fbx').write_bytes(FBX+b'fixture')
            (part/'Textures'/'finish.png').write_bytes(b'\x89PNG\r\n\x1a\nfixture-'+name.encode())
            entry={'name':'JEC_Finish' if duplicate else 'JEC_'+name,
                   'baseColor':'#292929','surface':'opaque','metallic':.25,'smoothness':.65,
                   'alpha':1,'coatWeight':.72 if name=='Body' else 0,'baseMap':'../outside.png' if escape and name=='Body' else 'Textures/finish.png'}
            (part/'materials.json').write_text(json.dumps({'version':1,'materials':[entry]}),encoding='utf-8')
            geometry={'meshCount':2,'triangleCount':300,'fbxSha256':stager.digest(part/f'{name}.fbx')} if name=='Body' else {'mesh_count':3,'triangles':450,'fbx_sha256':stager.digest(part/f'{name}.fbx')}
            if invalid_geometry and name=='Body': geometry['triangleCount']=0
            if stale_geometry and name=='Body': geometry['fbxSha256']='0'*64
            (part/'geometry.json').write_text(json.dumps(geometry),encoding='utf-8')
        return stager.compile_package(root,root/'Body/Body.fbx',root/'Details/Details.fbx',
                                      root/'Body/materials.json',root/'Details/materials.json',
                                      root/'Body/geometry.json',root/'Details/geometry.json')

    def stager(self):
        self.assertTrue((TOOLS/'stage_elcamino_assets.py').is_file(), 'reproducible El Camino staging helper missing')
        return importlib.import_module('Tools.stage_elcamino_assets')

    def test_package_keeps_both_models_and_texture_namespaces(self):
        with tempfile.TemporaryDirectory() as work:
            root=Path(work)/'source'
            plan=self.package(root)
            output=Path(work)/'asset'
            self.stager().apply_package(plan,output)
            self.assertEqual((output/'Body.fbx').read_bytes(),FBX+b'fixture')
            self.assertEqual((output/'Details.fbx').read_bytes(),FBX+b'fixture')
            data=json.loads((output/'ElCaminoMaterialCatalog.json').read_text(encoding='utf-8'))
            self.assertEqual([m['name'] for m in data['materials']],['JEC_Body','JEC_Details'])
            self.assertEqual([m['baseMap'] for m in data['materials']],['Textures/Body/finish.png','Textures/Details/finish.png'])
            self.assertNotEqual((output/'Textures/Body/finish.png').read_bytes(),(output/'Textures/Details/finish.png').read_bytes())
            self.assertEqual(len(data['sourceSha256']),8)
            self.assertEqual(data['geometry']['Body']['triangleCount'],300)
            self.assertEqual(data['geometry']['Details']['meshCount'],3)
            self.assertEqual(data['materials'][0]['coatWeight'],.72)

    def test_duplicate_material_names_fail_before_copy(self):
        with tempfile.TemporaryDirectory() as work:
            with self.assertRaisesRegex(ValueError,'duplicate material'):
                self.package(Path(work)/'source',duplicate=True)

    def test_texture_path_cannot_escape_source_art(self):
        with tempfile.TemporaryDirectory() as work:
            with self.assertRaisesRegex(ValueError,'unsafe texture path'):
                self.package(Path(work)/'source',escape=True)

    def test_invalid_export_geometry_counts_fail_before_staging(self):
        with tempfile.TemporaryDirectory() as work:
            with self.assertRaisesRegex(ValueError,'invalid geometry count'):
                self.package(Path(work)/'source',invalid_geometry=True)

    def test_stale_geometry_report_hash_fails_before_staging(self):
        with tempfile.TemporaryDirectory() as work:
            with self.assertRaisesRegex(ValueError,'geometry report FBX hash mismatch'):
                self.package(Path(work)/'source',stale_geometry=True)

    def test_report_changed_after_validation_fails_before_copy(self):
        with tempfile.TemporaryDirectory() as work:
            root=Path(work)/'source'
            plan=self.package(root)
            (root/'Body/geometry.json').write_text('{}',encoding='utf-8')
            output=Path(work)/'asset'
            with self.assertRaisesRegex(ValueError,'authored source changed after validation'):
                self.stager().apply_package(plan,output)
            self.assertFalse(output.exists())

    def test_import_and_bake_enforce_asset_not_placeholder_contract(self):
        importer=EDITOR/'ElCaminoImporter.cs'; bake=EDITOR/'ElCaminoBake.cs'
        self.assertTrue(importer.is_file(),'scoped El Camino importer missing')
        self.assertTrue(bake.is_file(),'authored El Camino prefab bake missing')
        src=importer.read_text(encoding='utf-8-sig'); assembly=bake.read_text(encoding='utf-8-sig')
        for token in ('Assets/Art/JesseElCamino/', 'isReadable=true', 'preserveHierarchy=true',
                      'ModelImporterNormals.Import', 'CalculateMikk', 'TextureImporterType.NormalMap', 'sRGBTexture'):
            self.assertIn(token,src)
        for token in ('Assets/Resources/NM/ElCamino.prefab','Body.fbx','Details.fbx','ElCaminoMaterialCatalog.json',
                      'HDMaterial.ValidateMaterial','_CoatMask','PrefabUtility.SaveAsPrefabAsset','MeshRenderer','subMeshCount==1',
                      'ValidatePacketGeometry','expected.triangleCount','expected.meshCount','ABQ ELCAMINO PACKET GEOMETRY','SHA256.Create()','actualHash','IsMirrorGeometry','coreBounds.size.x','mirror-inclusive envelope',
                      'JEC_DriverDoor','JEC_PassengerDoor','JEC_CrashHoodHull','JEC_Glass_Windshield',
                      'JEC_Glass_Passenger','JEC_Glass_Driver','JEC_Glass_Rear','JEC_Glass_Quarter_L','JEC_Glass_Quarter_R','JEC_Light_RearMarker_L','JEC_Light_RearMarker_R','JEC_Wheel_FL','JEC_Wheel_FR',
                      'JEC_Wheel_RL','JEC_Wheel_RR','JEC_DriverEye','JEC_Ignition','JEC_SteeringGrip_L',
                      'JEC_PedalGas','JEC_DriverThreshold','JEC_IgnitionKey','JEC_DoorPull','JEC_SpeedNeedle','JEC_TachNeedle','JEC_Exhaust_L','JEC_HoodSteam_L','JEC_HoodSteam_R','JEC_Light_Head_L','JEC_Light_Reverse_R'):
            self.assertIn(token,assembly)
        self.assertNotIn('CreatePrimitive',assembly,'no placeholder geometry in vehicle bake')
        self.assertIn('if(renderer==proxy)continue;',assembly,'invisible hood query mesh must not require a painted material')
        for token in ('OrientPivot','savedWorldPose','JEC_DriverDoor','JEC_PassengerDoor','Vector3.Dot(root.InverseTransformDirection(Exact(root,', 'pivot must be an empty'):
            self.assertIn(token,assembly)
        self.assertIn('GetComponent<MeshRenderer>().bounds.center',assembly,'glass orientation must use actual geometry, not object origin')

    def test_finish_trials_are_scoped_to_el_camino_materials(self):
        path=ROOT/'Albuquerque/Assets/Game/ElCaminoFinish.cs'
        self.assertTrue(path.is_file(),'localized finish tuning helper missing')
        src=path.read_text(encoding='utf-8-sig')
        for token in ('JEC_Body_BlackPaint','JEC_Body_RedStripe','JEC_Body_Glass','Balanced','EnvironmentReflection','ClearEnvironmentReflection','ProductionProfile',
                      '_CoatMask','_Smoothness','_ReceivesSSR','_EnableBlendModePreserveSpecularLighting','HDMaterial.ValidateMaterial'):
            self.assertIn(token,src)
        self.assertNotIn('GraphicsSettings',src)
        self.assertNotIn('QualitySettings',src)
        bake=(EDITOR/'ElCaminoBake.cs').read_text(encoding='utf-8-sig')
        self.assertIn('ElCaminoFinish.Apply(mat,ABQ.ElCaminoFinish.ProductionProfile)',bake)
        visual=(ROOT/'Albuquerque/Assets/Game/ElCaminoVisualProbe.cs').read_text(encoding='utf-8-sig')
        for token in ('-abqElCaminoFinish','-abqElCaminoFinishOnly','new Material','ElCaminoFinish.Apply','ElCaminoRearPlate','ABQ ELCAMINO FINISH'):
            self.assertIn(token,visual)

    def test_vehicle_and_visual_probes_dispatch_explicitly(self):
        probe=(ROOT/'Albuquerque/Assets/Game/Probe.cs').read_text(encoding='utf-8-sig')
        self.assertIn('"-abqElCamino"',probe)
        self.assertIn('yield return ElCaminoVehicleTest()',probe)
        self.assertIn('"-abqElCaminoVisual"',probe)
        self.assertIn('yield return ElCaminoVisualTest()',probe)
        path=ROOT/'Albuquerque/Assets/Game/ElCaminoVisualProbe.cs'
        self.assertTrue(path.is_file(),'actual GPU car camera proof missing')
        src=path.read_text(encoding='utf-8-sig')
        for token in ('GraphicsDeviceType.Null','walker.MesaCar','walker.JesseCar','CaptureActualCamera','Snap("ElCaminoGameParked"','Physics.RaycastAll','Physics.OverlapBox','both Jesse garage approach lanes remain clear','ElCaminoHouseParking','ElCaminoFrontQuarter','ElCaminoRearQuarter','ElCaminoSide','ElCaminoRearBed','ElCaminoInterior','ElCaminoWheelClose','ElCaminoPassengerDashboard','ElCaminoRearCabin','ElCaminoFootwell','ElCaminoDoorTrim','ElCaminoBodyEdge','CheckCabinClosure','TryRaySurface','kick panel','rear parcel shelf','headliner','interior sill','toe board','rear header seal','ABQ ELCAMINO VISUAL complete'):
            self.assertIn(token,src)
        self.assertNotIn('CreatePrimitive',src)
