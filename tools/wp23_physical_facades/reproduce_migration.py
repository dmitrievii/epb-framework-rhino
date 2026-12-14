from pathlib import Path
import re, shutil, hashlib, csv, json, sys
if len(sys.argv)!=3: raise SystemExit('Usage: reproduce_migration.py <Batch_B_source_dir> <fresh_target_dir>')
base=Path(sys.argv[1]).resolve()
out=Path(sys.argv[2]).resolve()
if out.exists(): shutil.rmtree(out)
shutil.copytree(base,out,ignore=shutil.ignore_patterns('bin','obj','.vs','.git'))
r=out/'src/IVANCALC.Eaw.Grasshopper/Runtime'
namespace='IVANCALC.Eaw.Grasshopper.Runtime'
nslist=[]

# split one type into unchanged DTO/enum definitions in public facade and full physical implementation in domain class.
def split(source_name,target_name,domain,aliases,record_names,legacy_methods,legacy_constants=[]):
    src=r/(source_name+'.cs')
    txt=src.read_text()
    original=txt
    idx=txt.index('public static class '+source_name)
    prefix=txt[:idx]
    body=txt[idx:].replace('public static class '+source_name,'public static class '+target_name,1)
    recs=[]
    for nm in record_names:
        start=body.find('    public sealed record '+nm+'(')
        if start<0: raise RuntimeError(f'cannot find record {nm} from {source_name}')
        op=body.index('(',start); depth=0; end=None
        for j in range(op,len(body)):
            if body[j]=='(': depth+=1
            elif body[j]==')':
                depth-=1
                if depth==0:
                    k=j+1
                    while k<len(body) and body[k].isspace(): k+=1
                    if body[k]!=';': raise RuntimeError('record end expected ;')
                    end=k+1
                    while end<len(body) and body[end]=='\n': end+=1
                    break
        if end is None: raise RuntimeError('unterminated record '+nm)
        recs.append(body[start:end].rstrip())
        body=body[:start]+'\n'+body[end:]
    coreprefix=prefix.replace('namespace '+namespace+';',f'namespace {namespace}.{domain};\n\nusing {namespace};')
    alias_lines='\n'+''.join(f'using {nm} = global::{namespace}.{source_name}.{nm};\n' for nm in record_names)+'\n'
    doc_start=coreprefix.find('/// <summary>')
    if doc_start<0: raise RuntimeError('XML documentation anchor missing '+source_name)
    coreprefix=coreprefix[:doc_start]+alias_lines+coreprefix[doc_start:]
    domain_file=r/domain/(target_name+'.cs')
    domain_file.parent.mkdir(parents=True,exist_ok=True)
    domain_file.write_text(coreprefix+body)
    # facade preserves nested records, const values and surface methods
    fac=f'using System;\nusing System.Collections.Generic;\nusing IVANCALC.Eaw.Grasshopper.Goo;\n\nnamespace {namespace};\n\n'
    fac+=f'/// <summary>Compatibility API: calculations are executed only by {domain}.{target_name}. Retain nested DTO types and public signatures.</summary>\n'
    fac+=f'public static class {source_name}\n{{\n'
    for c in legacy_constants:
        m=re.search(r'^    public const string '+re.escape(c)+r'\s*=[\s\S]*?;(?=\n)',original,re.M|re.S)
        if not m: raise RuntimeError('constant not found '+c)
        fac+=m.group(0)+'\n'
    for rec in recs: fac+='\n'+rec+'\n'
    for method in legacy_methods:
        fac+='\n    '+method+'\n'
    fac+='}\n'
    src.write_text(fac)
    nslist.append(dict(old=source_name,new=target_name,namespace=namespace+'.'+domain,records=record_names,old_bytes=len(original.encode()),facade_bytes=len(fac.encode()),canonical_bytes=len((coreprefix+body).encode())))

split('StageGEn15316C3SharedHydraulicsRuntime','FixedSpeedParallelHydronicNetworkSolver','Hydronics',[],['Hour'],[
 '''public static Hour Solve(EawStage4C3HydraulicNetwork network,
        IReadOnlyDictionary<string,double> zoneRequestKwh,
        IReadOnlyDictionary<string,EawHourlyC4HydronicBoundary> emitters,
        int i,int n,double hours=1d)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Hydronics.FixedSpeedParallelHydronicNetworkSolver.Solve(network,zoneRequestKwh,emitters,i,n,hours);'''
],['Boundary'])

split('StageGEn15316AnnexC4PhysicalRuntime','En15316AnnexC4EmitterModel','Emission',[],['Inputs','Result','OnStateCapacity'],[
 '''public static double LogMeanWaterToRoomDeltaK(double flowTemperatureC, double returnTemperatureC,
        double indoorTemperatureC)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.LogMeanWaterToRoomDeltaK(flowTemperatureC,returnTemperatureC,indoorTemperatureC);''',
 '''public static OnStateCapacity EvaluateOnCapacity(
        double roomC, double sourceFlowC, double nominalPowerKw,
        double nominalMeanWaterToAirDeltaK, double nominalWaterDeltaK,
        double emitterExponent, double waterHeatCapacityKwhM3K,
        double maximumEmitterFlowC, bool mixingValve, double flowFraction=1d)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.EvaluateOnCapacity(roomC,sourceFlowC,nominalPowerKw,nominalMeanWaterToAirDeltaK,nominalWaterDeltaK,emitterExponent,waterHeatCapacityKwhM3K,maximumEmitterFlowC,mixingValve,flowFraction);''',
 '''public static Result Execute(Inputs p)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.Execute(p);'''
],['Source','ModelBoundary'])

# generation: preserve global DTO in original namespace and move entire internal implementation
src=r/'HourlyGenerationRuntime.cs'
txt=src.read_text(); idx=txt.index('public static class StageHUniversalHourlyGenerationRuntime')
head=txt[:idx]
core=txt[idx:].replace('public static class StageHUniversalHourlyGenerationRuntime','public static class HourlyHeatGenerationDispatcher',1)
cohead='using IVANCALC.Eaw.Grasshopper.Goo;\nusing IVANCALC.Eaw.Normative.At2025.H5056_1;\nusing IVANCALC.Eaw.Grasshopper.Runtime;\n\nnamespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;\n\n'
(r/'Generation'/'HourlyHeatGenerationDispatcher.cs').write_text(cohead+core)
fac='''/// <summary>Binary-compatible generation facade. The domain dispatcher is the sole computation authority.</summary>
public static class StageHUniversalHourlyGenerationRuntime
{
    public static IReadOnlyList<EawHourlyGenerationResult> ExecuteSeries(
        EawUniversalGenerationPlant plant,IReadOnlyList<EawHourlyGenerationRequest> steps,
        EawHourlyGenerationState? initialState=null)
        => Generation.HourlyHeatGenerationDispatcher.ExecuteSeries(plant,steps,initialState);

    public static EawHourlyGenerationResult Step(
        EawUniversalGenerationPlant plant,EawHourlyGenerationRequest input,
        EawHourlyGenerationState? previousState=null)
        => Generation.HourlyHeatGenerationDispatcher.Step(plant,input,previousState);
}
'''
src.write_text(head+fac)
nslist.append(dict(old='StageHUniversalHourlyGenerationRuntime',new='HourlyHeatGenerationDispatcher',namespace=namespace+'.Generation',records=['top-level EawHourlyGeneration*'],old_bytes=len(txt.encode()),facade_bytes=len((head+fac).encode()),canonical_bytes=len((cohead+core).encode())))

# switch internal call sites; leave nested DTO definitions and compatibility uses unchanged
replace={
'StageGEn15316C3SharedHydraulicsRuntime.Solve':'global::IVANCALC.Eaw.Grasshopper.Runtime.Hydronics.FixedSpeedParallelHydronicNetworkSolver.Solve',
'StageGEn15316AnnexC4PhysicalRuntime.LogMeanWaterToRoomDeltaK':'global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.LogMeanWaterToRoomDeltaK',
'StageGEn15316AnnexC4PhysicalRuntime.EvaluateOnCapacity':'global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.EvaluateOnCapacity',
'StageGEn15316AnnexC4PhysicalRuntime.Execute':'global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.Execute',
'StageHUniversalHourlyGenerationRuntime.Step':'global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step',
'StageHUniversalHourlyGenerationRuntime.ExecuteSeries':'global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.ExecuteSeries',
}
mod=[]
for f in sorted(r.glob('*.cs')):
    if f.stem in {x['old'] for x in nslist}: continue
    old=f.read_text(); new=old
    for a,b in replace.items(): new=new.replace(a,b)
    if old!=new:
        f.write_text(new); mod.append((str(f.relative_to(out)),sum(old.count(a) for a in replace)))
# compatibility tests project
proj=out/'tests/IVANCALC.Eaw.WP23R4C.PhysicalFacades.Tests'
proj.mkdir(exist_ok=True)
(proj/'IVANCALC.Eaw.WP23R4C.PhysicalFacades.Tests.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup><ItemGroup><ProjectReference Include="../../src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj" /></ItemGroup></Project>''')
(proj/'Program.cs').write_text(r'''using System;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Emission;
using IVANCALC.Eaw.Grasshopper.Runtime.Hydronics;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;

static class Test
{
  static int n;
  static void Check(bool truth,string name){if(!truth)throw new Exception("FAIL: "+name); n++;}
  static void Equal(double a,double b,string name){Check(BitConverter.DoubleToInt64Bits(a)==BitConverter.DoubleToInt64Bits(b),name);}
  static void Main(){
    // Exact public nested DTOs continue to be used by new canonical implementations.
    Check(typeof(StageGEn15316C3SharedHydraulicsRuntime.Hour).DeclaringType==typeof(StageGEn15316C3SharedHydraulicsRuntime),"hydro DTO owner");
    Check(typeof(StageGEn15316AnnexC4PhysicalRuntime.Result).DeclaringType==typeof(StageGEn15316AnnexC4PhysicalRuntime),"emitter DTO owner");
    Check(typeof(StageGEn15316AnnexC4PhysicalRuntime.Inputs).DeclaringType==typeof(StageGEn15316AnnexC4PhysicalRuntime),"input DTO owner");
    Check(typeof(StageGEn15316AnnexC4PhysicalRuntime.OnStateCapacity).DeclaringType==typeof(StageGEn15316AnnexC4PhysicalRuntime),"capacity DTO owner");
    Check(typeof(EawHourlyGenerationResult).DeclaringType is null,"global generation result DTO");
    Check(StageGEn15316C3SharedHydraulicsRuntime.Boundary==FixedSpeedParallelHydronicNetworkSolver.Boundary,"hydraulic boundary");
    Check(StageGEn15316AnnexC4PhysicalRuntime.Source==En15316AnnexC4EmitterModel.Source,"emitter source");
    Check(StageGEn15316AnnexC4PhysicalRuntime.ModelBoundary==En15316AnnexC4EmitterModel.ModelBoundary,"emitter boundary");
    Check(typeof(StageGEn15316C3SharedHydraulicsRuntime).GetMethod("Solve") is not null,"legacy hydro method");
    Check(typeof(StageHUniversalHourlyGenerationRuntime).GetMethod("Step") is not null,"legacy generator step");
    Check(typeof(StageHUniversalHourlyGenerationRuntime).GetMethod("ExecuteSeries") is not null,"legacy generator series");
    Check(typeof(StageGEn15316AnnexC4PhysicalRuntime).GetMethod("Execute") is not null,"legacy emitter execute");
    Check(typeof(StageGEn15316AnnexC4PhysicalRuntime).GetMethod("EvaluateOnCapacity") is not null,"legacy emitter capacity");
    foreach(var (flow,ret,room) in new[]{(60d,40d,20d),(45d,35d,21d),(22d,21d,21d),(21.0001d,21.000099d,21d)})
      Equal(StageGEn15316AnnexC4PhysicalRuntime.LogMeanWaterToRoomDeltaK(flow,ret,room),En15316AnnexC4EmitterModel.LogMeanWaterToRoomDeltaK(flow,ret,room),"LMTD parity");
    var a=StageGEn15316AnnexC4PhysicalRuntime.EvaluateOnCapacity(21,55,3,35,10,1.3,1.16,70,false);
    var b=En15316AnnexC4EmitterModel.EvaluateOnCapacity(21,55,3,35,10,1.3,1.16,70,false);
    Equal(a.HeatPowerKw,b.HeatPowerKw,"capacity heat parity");
    Equal(a.ReturnTemperatureC,b.ReturnTemperatureC,"capacity return parity");
    var x=new StageGEn15316AnnexC4PhysicalRuntime.Inputs(2,1,1,21,55,3,35,10,1.3,1.16,70,1,false);
    var old=StageGEn15316AnnexC4PhysicalRuntime.Execute(x);
    var newer=En15316AnnexC4EmitterModel.Execute(x);
    Equal(old.DeliveredRoomHeatKwh,newer.DeliveredRoomHeatKwh,"emission heat parity");
    Equal(old.FirstLawResidualKwh,newer.FirstLawResidualKwh,"emission closure parity");
    Check(old.Equals(newer),"emission record equality");
    foreach(var cls in new[]{typeof(StageGEn15316C3SharedHydraulicsRuntime),typeof(StageGEn15316AnnexC4PhysicalRuntime),typeof(StageHUniversalHourlyGenerationRuntime)})
      Check(cls.IsAbstract&&cls.IsSealed,"legacy static facade");
    Console.WriteLine($"WP23 R4C PHYSICAL FACADE TESTS: {n}/{n} PASS");
  }
}
''')
print(json.dumps({'migrated':nslist,'call_sites':mod},indent=2))
