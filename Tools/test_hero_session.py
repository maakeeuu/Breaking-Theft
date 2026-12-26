"""Standalone session checkpoint contracts; compile the actual production policy."""
from pathlib import Path
import shutil, subprocess, tempfile, unittest
from xml.sax.saxutils import escape
from test_map_navigation import find_managed
ROOT=Path(__file__).resolve().parents[1]
class HeroSessionContracts(unittest.TestCase):
    def test_session_policy(self):
        dotnet=shutil.which('dotnet')
        if not dotnet:self.skipTest('requires .NET SDK')
        try:managed=find_managed()
        except SystemExit as error:self.skipTest(str(error))
        major=max(int(x.split('.')[0]) for x in subprocess.check_output([dotnet,'--list-sdks'],text=True).splitlines() if x and x[0].isdigit())
        with tempfile.TemporaryDirectory(prefix='abq-hero-session-') as tmp:
            proj=Path(tmp)/'HeroSession.csproj'
            files=['Albuquerque/Assets/Game/HeroSession.cs','Tools/HeroSessionContracts.cs']
            sources=''.join(f'<Compile Include="{escape(str(ROOT/f))}" />' for f in files)
            ref=escape(str(managed/'UnityEngine.CoreModule.dll'))
            proj.write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{major}.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Reference Include="UnityEngine.CoreModule"><HintPath>{ref}</HintPath></Reference>{sources}</ItemGroup></Project>',encoding='utf-8')
            self.assertEqual(subprocess.call([dotnet,'run','--project',str(proj)],cwd=tmp),0)

    def test_production_session_wiring(self):
        root=ROOT/'Albuquerque/Assets'
        cast=(root/'Game/Cast.cs').read_text(encoding='utf-8-sig')
        walk=(root/'Game/Walk.cs').read_text(encoding='utf-8-sig')
        selector=(root/'Interface/CastSelector.cs').read_text(encoding='utf-8-sig')
        self.assertIn('walk.PrepareHeroSwitch',cast)
        self.assertLess(cast.index('walk.PrepareHeroSwitch'),cast.index('IsJesse = jesse;'))
        self.assertIn('walk.CompleteHeroSwitch',cast)
        self.assertIn('!cast.CanSwitch',selector)
        self.assertIn('HeroSession',walk)
        self.assertIn('Physics.CheckCapsule',walk)
        self.assertIn('Physics.Raycast',walk)
        self.assertIn('HDCamera.GetOrCreate(view).Reset()',walk)
        self.assertNotIn('PlayerPrefs', (root/'Game/HeroSession.cs').read_text(encoding='utf-8-sig'))

if __name__=='__main__':unittest.main()
