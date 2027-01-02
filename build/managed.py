#!/usr/bin/env python3
"""One managed entry point; no Rhino SDK or installation required."""
import argparse, os, pathlib, subprocess, sys
ROOT=pathlib.Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser();p.add_argument('--solution',action='store_true',help='Build all managed production projects');a=p.parse_args()
dotnet=[sys.executable,str(ROOT/'build/local_dotnet.py')] if os.environ.get('EPB_LOCAL_SDK')=='1' else [os.environ.get('DOTNET','dotnet')]
project=ROOT/('EPB.sln' if a.solution else 'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
cmd=[*dotnet,'build',str(project),'-c','Release','-p:UseGrasshopperStubs=true','-p:UseSharedCompilation=false','-m:2']
cmd.append('-p:Platform=Any CPU' if a.solution else '-p:Platform=amd64')
rc=subprocess.run(cmd,cwd=ROOT).returncode
if rc:sys.exit(rc)
sys.exit(subprocess.run([sys.executable,str(ROOT/"build/check_release.py")]+(["--solution"] if a.solution else []),cwd=ROOT).returncode)
