"""Run production C# with only Unity scalar math replaced by its portable equivalent.
Requires .NET SDK 8 or later; no Unity editor/player or source-tree output.
"""
from functools import lru_cache
from pathlib import Path
import tempfile, subprocess, shutil, re
ROOT=Path(__file__).resolve().parents[1]
GAME=ROOT/'Albuquerque/Assets/Game'

@lru_cache(maxsize=2)
def run(mode):
    tmp=Path(tempfile.mkdtemp(prefix='abq-weight-contract-'))
    for src in [GAME/f for f in ('VehicleMass.cs','CarTraction.cs','CarTractionCheck.cs','WorkshopCheck.cs')]+list((ROOT/'Tools/VehicleWeightContracts').glob('*.cs')):
        shutil.copyfile(src,tmp/src.name)
    s=(GAME/'CarService.cs').read_text(encoding='utf-8-sig')
    force=s[s.index('        internal static int TunePercent'):s.index('        internal bool CanService')]
    dyn=(GAME/'CarDynamics.cs').read_text(encoding='utf-8-sig')
    limits='\n'.join(re.findall(r'internal const float (?:ForwardLimit|ElCaminoLimit)=[^;]+;',dyn))
    (tmp/'Car.cs').write_text('using UnityEngine;namespace ABQ{internal class Car{'+limits+force+'}}',encoding='utf-8')
    sdks=subprocess.check_output(['dotnet','--list-sdks'],text=True)
    major=max(map(int,re.findall(r'^(\d+)\.',sdks,re.M)))
    if major<8: raise RuntimeError('.NET SDK 8 or later required')
    (tmp/'vehicle.csproj').write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net{major}.0</TargetFramework><OutputType>Exe</OutputType><DefineConstants>UNITY_EDITOR</DefineConstants></PropertyGroup></Project>')
    cmd=subprocess.run(['dotnet','run','--project',str(tmp/'vehicle.csproj'),'--',mode],capture_output=True,encoding='utf-8',errors='replace',timeout=90)
    if cmd.returncode: raise AssertionError(cmd.stdout+'\n'+cmd.stderr)
    return cmd.stdout
