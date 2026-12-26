"""Run the actual camera timing/framing policy, including the long-distance cut."""
import shutil, subprocess, tempfile, unittest
from pathlib import Path
from xml.sax.saxutils import escape
ROOT=Path(__file__).resolve().parents[1]
class SwitchFlightContract(unittest.TestCase):
    def test_authored_flight(self):
        dotnet=shutil.which("dotnet")
        if not dotnet: self.skipTest("requires .NET SDK")
        major=max(int(x.split('.')[0]) for x in subprocess.check_output([dotnet,'--list-sdks'],text=True).splitlines() if x and x[0].isdigit())
        with tempfile.TemporaryDirectory(prefix="abq-flight-") as tmp:
            fs=['Albuquerque/Assets/Game/SwitchFlightTiming.cs','Tools/SwitchFlightContracts.cs']
            c=''.join(f'<Compile Include="{escape(str(ROOT/f))}" />' for f in fs)
            p=Path(tmp)/'Flight.csproj';p.write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{major}.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>{c}</ItemGroup></Project>')
            self.assertEqual(subprocess.call([dotnet,'run','--project',str(p)],cwd=tmp),0)
if __name__=='__main__':unittest.main()
