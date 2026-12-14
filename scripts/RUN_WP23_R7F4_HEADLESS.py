#!/usr/bin/env python3
"""R7F4 scoped headless qualification; no native Rhino or new-physics admission."""
from pathlib import Path
import os
import shutil
import subprocess
import tempfile
from xml.sax.saxutils import escape

root = Path(__file__).resolve().parents[1]
os.chdir(root)
env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1')
env.pop('VERSION', None)
flags = ['-p:MonolithicGhaBuild=true', '-p:UseGrasshopperStubs=true', '-p:UseSharedCompilation=false']
ui = 'tests/IVANCALC.Eaw.Grasshopper.Phase72311.Repair11ZoneManagerUi.Tests'

def run(*args):
    print('+', *args, flush=True)
    subprocess.run(args, check=True, env=env)

def binary(folder, name):
    paths = [p for p in (root / folder / 'bin').rglob(name) if 'Release' in p.parts and 'net8.0' in p.parts]
    if not paths:
        raise FileNotFoundError(name)
    return max(paths, key=lambda p: p.stat().st_mtime_ns)

run('dotnet', 'build', ui, '-c', 'Release', *flags, '-m:1')
run('dotnet', 'run', '--no-build', '-c', 'Release', '--project', ui, *flags)
for project in ('IVANCALC.Eaw.R7C.Generation.Tests', 'IVANCALC.Eaw.R7E.Storage.Tests'):
    run('dotnet', 'run', '-c', 'Release', '--project', 'tests/' + project, '-p:UseSharedCompilation=false')
run('dotnet', 'run', '-c', 'Release', '--project', 'tools/wp23_r7e/NativeSyntaxCheck', '--', str(root))
monolith = binary('src/IVANCALC.Eaw.Grasshopper', 'IVANCALC.Eaw.Grasshopper.dll')
stub = binary('tools/IVANCALC.Eaw.Grasshopper.ApiStubs', 'IVANCALC.Eaw.Grasshopper.ApiStubs.dll')
run('dotnet', 'run', '-c', 'Release', '--project', 'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests', '-p:UseSharedCompilation=false', '--', '--cold-load', str(monolith))
run('dotnet', 'run', '-c', 'Release', '--project', 'tests/IVANCALC.Eaw.EN15316Part2.Stage4A.FrozenEmission.Tests', *flags)
# The original annual project references both BuildingIntegration and GH. The
# monolith already contains BuildingIntegration, so use only the built monolith
# and the API stubs. Preserve the exact original numerical Program.cs.
with tempfile.TemporaryDirectory(prefix='wp23_r7f4_annual_') as tmp:
    t = Path(tmp)
    shutil.copyfile(root / 'tests/IVANCALC.Eaw.WP05R7.StageCFullYear.Tests/Program.cs', t / 'Program.cs')
    references = ''.join(f'<Reference Include="{p.stem}"><HintPath>{escape(str(p))}</HintPath></Reference>' for p in (monolith, stub))
    (t / 'Annual.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings><TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup><ItemGroup>' + references + '</ItemGroup></Project>', encoding='utf-8')
    run('dotnet', 'run', '-c', 'Release', '--project', str(t / 'Annual.csproj'), '-p:UseSharedCompilation=false')
print('R7F4 scoped headless suite complete; native campaign and new physical integration remain separate.')
