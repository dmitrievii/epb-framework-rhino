#!/usr/bin/env python3
"""Generate the targeted test harness from the inherited (unmodified) regression source."""
import argparse
from pathlib import Path
from xml.sax.saxutils import escape
p=argparse.ArgumentParser(); p.add_argument('assembly_dir',type=Path); p.add_argument('output_dir',type=Path); a=p.parse_args()
r=Path(__file__).resolve().parents[1]; fixtures=r/'tests/IVANCALC.Eaw.R7H6.E5C1.Tests'; program=(r/'tests/IVANCALC.Eaw.R7H3.Topology.Tests/Program.cs').read_text(encoding='utf-8-sig')
def once(source,old,new):
    if source.count(old)!=1: raise ValueError('Unexpected inherited fixture anchor: '+old)
    return source.replace(old,new,1)
program='using BR=IVANCALC.Eaw.Grasshopper.Runtime.Generation.R7H6HourlyBoundaryResolution;\n'+program
anchor='Console.WriteLine($"R7H6D4A FINAL: {n}/{n} PASS");'
program=once(program,anchor,anchor+'\n'+(fixtures/'FixtureInjection.cs.txt').read_text())
anchor='        var req=new Native.Request(model.R7H6PhysicalSnapshot.Fingerprint,hyd,env,"MODEL:E1:"+e1Case,Hours:hours,Supplemental:supplement);'
program=once(program,anchor,'        hyd=hyd with {Dhw=hyd.Dhw.Select(d=>d with {Evidence="MODEL:E5C1 matched fixture: "+d.Evidence}).ToArray()};\n'+anchor)
anchor='var run=nativeDisk is null?D4Solve(model,Native.Route,true,req,annualSolar):Native.ExecuteDiskBacked(nativeDisk,model,req,true,annualSolar);'
program=once(program,anchor,(fixtures/'AnnualInjection.cs.txt').read_text())
a.output_dir.mkdir(parents=True,exist_ok=True);(a.output_dir/'Program.cs').write_text(program,encoding='utf-8')
refs=''.join(f'<Reference Include="{name}"><HintPath>{escape(str((a.assembly_dir/(name+".dll")).resolve()))}</HintPath></Reference>' for name in ('IVANCALC.Eaw.Grasshopper','IVANCALC.Eaw.Grasshopper.ApiStubs'))
(a.output_dir/'probe.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><LangVersion>preview</LangVersion><AssemblyName>IVANCALC.Eaw.R7H3.Topology.Tests</AssemblyName><UseAppHost>false</UseAppHost></PropertyGroup><ItemGroup>'+refs+'</ItemGroup></Project>\n')
