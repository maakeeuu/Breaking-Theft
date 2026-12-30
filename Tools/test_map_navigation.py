"""Compile the real map implementation in a temporary .NET harness (no Unity launch).
Set ABQ_UNITY_MANAGED to Unity's Managed/UnityEngine directory or the game's Managed directory.
Usage: py -3 -B Tools/test_map_navigation.py [case ...]
"""
from pathlib import Path
import os, shutil, subprocess, sys, tempfile, unittest
from xml.sax.saxutils import escape
ROOT=Path(__file__).resolve().parents[1]

def find_managed():
    candidates=[os.environ.get('ABQ_UNITY_MANAGED'),ROOT/'Windows'/'Breaking Theft_Data'/'Managed',Path('E:/unty/6000.7.1f1/Editor/Data/Managed/UnityEngine')]
    for path in candidates:
        if path and (Path(path)/'UnityEngine.CoreModule.dll').is_file():return Path(path)
    raise SystemExit('Set ABQ_UNITY_MANAGED to a directory with UnityEngine.CoreModule.dll.')

def main(cases=None):
    dotnet=shutil.which('dotnet')
    if not dotnet:raise SystemExit('A .NET SDK is required for the standalone map contracts.')
    sdks=subprocess.check_output([dotnet,'--list-sdks'],text=True).splitlines()
    if not sdks:raise SystemExit('No .NET SDK installed.')
    sdk_major=max(int(line.split('.')[0]) for line in sdks if line and line[0].isdigit())
    managed=find_managed(); modules=['UnityEngine.CoreModule','UnityEngine.ManagedKernelModule','UnityEngine.IMGUIModule','UnityEngine.PhysicsModule','UnityEngine.InputLegacyModule','UnityEngine.TextRenderingModule']
    files=['Albuquerque/Assets/Interface/MapNavigation.cs','Albuquerque/Assets/Interface/CarView.cs','Albuquerque/Assets/Interface/HousePlan.cs','Albuquerque/Assets/Game/RoadNetwork.cs','Albuquerque/Assets/Game/CityBuildings.cs','Albuquerque/Assets/Game/PollosSite.cs','Albuquerque/Assets/Game/VehicleWorldPolicy.cs','Tools/MapContracts.cs']
    # Disable default compile items; compile tracked sources directly, never copies of the implementation.
    with tempfile.TemporaryDirectory(prefix='abq-map-contracts-') as tmp:
        project=Path(tmp)/'MapContracts.csproj';refs=''.join(f'<Reference Include="{m}"><HintPath>{escape(str(managed/(m+".dll")))}</HintPath></Reference>' for m in modules if (managed/(m+'.dll')).exists())
        # Unity's Quaternion.Euler is an engine ECall; the pure atlas tests
        # need only the real site coordinates. Substitute its mathematically
        # identical 180-degree Y quaternion in this temporary dependency copy.
        site=(ROOT/'Albuquerque/Assets/Game/JesseHouseSite.cs').read_text(encoding='utf-8-sig')
        native='Quaternion.Euler(0, 180f, 0)'
        if native not in site:raise SystemExit('Jesse orientation changed: review the standalone ECall adapter.')
        adapted=Path(tmp)/'JesseHouseSite.offline.cs';adapted.write_text(site.replace(native,'new Quaternion(0, 1, 0, 0)'),encoding='utf-8')
        sources=''.join(f'<Compile Include="{escape(str(ROOT/f))}" />' for f in files)+f'<Compile Include="{escape(str(adapted))}" />'
        project.write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{sdk_major}.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><ImplicitUsings>disable</ImplicitUsings><NoWarn>0649;0169;0414</NoWarn></PropertyGroup><ItemGroup>{refs}{sources}</ItemGroup></Project>',encoding='utf-8')
        return subprocess.call([dotnet,'run','--project',str(project),'--',*(sys.argv[1:] if cases is None else cases)],cwd=tmp)
class MapNavigationContracts(unittest.TestCase):
    def test_real_map_contracts(self):
        if not shutil.which('dotnet'):self.skipTest('standalone map contracts require a .NET SDK')
        try:find_managed()
        except SystemExit as error:self.skipTest(str(error))
        self.assertEqual(main([]),0,'production map contracts failed')

if __name__=='__main__':raise SystemExit(main())
