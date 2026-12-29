"""Execute the actual road/landmark C# against an offline geometry boundary model.

The .NET harness captures mesh and object data, not Unity-native behavior.
Requires an installed .NET SDK; no Unity process, GPU or third-party packages.
"""
import gzip
import struct
from pathlib import Path
from tempfile import TemporaryDirectory
import re
import shutil
import subprocess
import unittest
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Albuquerque/Assets/Game"
DOTNET = shutil.which("dotnet")


class RoadLandmarkModel(unittest.TestCase):
    def test_authored_tar_uv_phase_matches_geometry_contract(self):
        # Float32 archive corners provide independent evidence for the
        # projection constants used by the compiled C# boundary test.
        with gzip.open(ROOT / "Albuquerque/Assets/Art/WhiteHouse.abq", "rb") as f:
            u32 = lambda: struct.unpack("<I", f.read(4))[0]
            for _ in range(u32()):
                name = f.read(u32()).decode("utf-8")
                nv, ni = u32(), u32()
                if name != "Street__FtTar":
                    f.seek(nv * 32 + ni * 4, 1)
                    continue
                vertices = list(struct.iter_unpack("<8f", f.read(nv * 32)))
                top = [corner for corner in vertices if corner[4] > 0.99]
                self.assertGreater(len(top), 0)
                # Side and underside faces use a different local projection.
                for x, _, z, nx, ny, nz, u, v in top:
                    self.assertAlmostEqual(u, x / .89 - 3.12172656, delta=0.00001)
                    self.assertAlmostEqual(v, z / .89 + 26.29775416, delta=0.00001)
                return
            self.fail("archive has no Street__FtTar")
    @unittest.skipUnless(DOTNET, "requires .NET SDK for C# geometry model")
    def test_real_road_and_city_sources(self):
        sdks = subprocess.check_output([DOTNET, "--list-sdks"], text=True)
        majors = [int(x) for x in re.findall(r"^(\d+)\.", sdks, re.M)]
        if not majors or max(majors) < 6:
            self.skipTest("requires .NET SDK 6+")
        sources = [ROOT / "Tools/RoadGeometryHarness.cs", ASSETS / "RoadNetwork.cs",
                   ASSETS / "CityBuildings.cs", ASSETS / "PollosSite.cs", ASSETS / "JesseHouseSite.cs"]
        # Extract the exact pure methods from Street.cs, omitting Unity-only physics.
        street = (ASSETS / "Street.cs").read_text(encoding="utf-8")
        constants = street[street.index("        internal const float Limit") : street.index("        const float TerrainTileSize")]
        helpers = "\n".join(line for line in street.splitlines()
                            if line.strip().startswith(("static bool In(", "internal static bool IsRamp(")))
        district = ASSETS.parent / "World/Piermont"
        code = (district / "PiermontDistrict.cs").read_text(encoding="utf-8")
        sample = code[code.index("        internal static bool Sample(") : code.index("        void Initialize()")]
        dust = street[street.index("        internal static bool IsDustSurface(") : street.index("        // Supplemental ground")]
        fuel = (ASSETS / "FuelStations.cs").read_text(encoding="utf-8")
        lots = fuel[fuel.index("        static readonly Vector3[] sites") : fuel.index("        readonly Market[] shops")]
        onlot = fuel[fuel.index("        internal static bool OnLot(") : fuel.index("        internal static bool InShop(")]
        content = f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net{max(majors)}.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <ImplicitUsings>disable</ImplicitUsings>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <RestoreIgnoreFailedSources>true</RestoreIgnoreFailedSources>
    <NuGetAudit>false</NuGetAudit>
  </PropertyGroup>
  <ItemGroup>{"".join(f'<Compile Include="{escape(str(p))}" />' for p in sources)}<Compile Include="StreetSurface.cs" /></ItemGroup>
</Project>"""
        with TemporaryDirectory(prefix="abq-road-model-") as tmp:
            project = Path(tmp) / "RoadModel.csproj"
            project.write_text(content, encoding="utf-8")
            (Path(tmp) / "StreetSurface.cs").write_text(
                "using UnityEngine; namespace ABQ { internal static class Street {\n"
                + constants + helpers + "\n" + dust + "} partial class PiermontDistrict {"
                + sample + "} partial class FuelStations {" + lots + onlot + "} }", encoding="utf-8")
            shutil.copyfile(district / "Resources/Piermont.bytes", Path(tmp) / "Piermont.bytes")
            p = subprocess.run([DOTNET, "run", "--project", str(project), "--nologo"],
                               cwd=tmp, capture_output=True, text=True, timeout=90)
            print(p.stdout, end="")
            self.assertEqual(p.returncode, 0, p.stdout + p.stderr)


if __name__ == "__main__":
    unittest.main()
