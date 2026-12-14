from pathlib import Path
import hashlib,json,sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,cond):
    checks.append((name,bool(cond))); print(('PASS ' if cond else 'FAIL ')+name)
def t(p): return (R/p).read_text(encoding='utf-8')
def sha(p): return hashlib.sha256((R/p).read_bytes()).hexdigest()
cs=t('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
global_json=json.loads(t('global.json'))
build=t('scripts/BUILD_GHA.bat')
launcher=t('build.bat')
core=t('src/EPB/Core/IVANCALC.Epb.Core/Occupancy/EpbIndoorEnvironmentContracts.cs')
lib=t('src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024ProfileLibrary.cs')
resolver=t('src/IVANCALC.Eaw.BuildingIntegration/Building/HourlyOperatingResolution.cs')
vent=t('src/IVANCALC.Eaw.BuildingIntegration/Ventilation/HourlyVentilationControl.cs')
mat=t('src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs')
indoor=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/IndoorConditionsComponent.cs')
mix=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingUseTemplateComponent.cs')
cold=t('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
test=t('tests/IVANCALC.Eaw.ProfileLibraryExpansion.PLE4.Tests/Program.cs')
resource=json.loads(t('src/IVANCALC.Eaw.BuildingIntegration/Resources/sia2024_user_code_profile_library_v3.json'))
corrections=json.loads(t('reference/SIA2024/profile_library_user_corrections_v1.json'))
snap=json.loads(t('specification/phase7_22/profile_library_expansion_ple4_native_rhino_hotfix5_alpha29_monolithic_component_snapshot.json'))
hallen=next(b for b in resource['buildingTemplates'] if b['sourceName']=='XII Hallenbad')
expected_h={
 'SIA2024:3.01':5.0,'SIA2024:11.03':60.0,'SIA2024:12.01':10.0,
 'SIA2024:12.04':10.0,'SIA2024:12.07':5.0,'SIA2024:12.08':10.0}
hactual={x['profileId']:x['floorAreaPercent'] for x in hallen['entries']}
ck('alpha29 version','<Version>0.7.22-alpha.29</Version>' in cs and '<FileVersion>0.7.22.29</FileVersion>' in cs)
ck('alpha29 release identity','profile-library-expansion-ple4-native-rhino-hotfix5-zonegenerator-goo-namespace+AT2025+SIA2024' in cs)
ck('global.json prefers SDK8 then next major',global_json.get('sdk',{}).get('version')=='8.0.100' and global_json.get('sdk',{}).get('rollForward')=='major' and global_json.get('sdk',{}).get('allowPrerelease') is False)
ck('global.json no latestMajor forcing',global_json.get('sdk',{}).get('rollForward')!='latestMajor')
ck('BUILD_GHA accepts SDK8 preferred','if "%ACTIVE_DOTNET_MAJOR%"=="8" goto :sdk_policy_ok' in build and '8.x preferred' in build)
ck('BUILD_GHA accepts controlled SDK9 fallback','if "%ACTIVE_DOTNET_MAJOR%"=="9" (' in build and 'SDK9_FALLBACK=1' in build and '9.x controlled fallback' in build)
ck('BUILD_GHA rejects unsupported majors','Supported build SDK majors are 8' in build and 'and 9' in build)
ck('monolithic compiler host disables Dynamic PGO','set "DOTNET_TieredPGO=0"' in build and 'set "COMPlus_TieredPGO=0"' in build and 'Monolithic compiler host: DOTNET_TieredPGO=0' in build)
ck('CLR fatal retry is targeted','findstr /I /C:"0x80131506"' in build and 'Retrying once with stronger compiler-host JIT guards' in build)
ck('retry disables tiered compilation host-only','set "DOTNET_TieredCompilation=0"' in build and 'set "COMPlus_TieredCompilation=0"' in build)
ck('retry disables ReadyToRun host-only','set "DOTNET_ReadyToRun=0"' in build and 'set "COMPlus_ReadyToRun=0"' in build)
ck('compiler host guards cleared',all(x in build for x in ['set "DOTNET_TieredPGO="','set "COMPlus_TieredPGO="','set "DOTNET_TieredCompilation="','set "COMPlus_TieredCompilation="','set "DOTNET_ReadyToRun="','set "COMPlus_ReadyToRun="']))
ck('retry uses errorlevel labels not stale expansion','if not errorlevel 1 goto :monolithic_build_ok' in build and 'if errorlevel 1 goto :monolithic_build_fail' in build and 'MONOLITHIC_BUILD_CODE' not in build)
ck('launcher banner follows package version','GET_PACKAGE_VERSION.ps1' in launcher and 'Phase 7.22 PLE4 Native Build' in launcher and '0.7.17-alpha.1' not in launcher)
ck('frozen Python source SHA',sha('reference/SIA2024/config_generate_sia_source.py')=='7f6225ed32a605aaa8244ef484972144665330449e86918df1da62d9a26f6761')
ck('user correction overlay SHA',sha('reference/SIA2024/profile_library_user_corrections_v1.json')=='e69e19c3388778ae198641f47ad71d9b5c23bf341b310b24ef38b01b1a5dccbd')
ck('V3 resource SHA',sha('src/IVANCALC.Eaw.BuildingIntegration/Resources/sia2024_user_code_profile_library_v3.json')=='39feabda3694adfaca6092b8445369be768f23fbaa72ff227f6ffad1f0f0690f')
ck('V2 historical resource remains frozen',sha('src/IVANCALC.Eaw.BuildingIntegration/Resources/sia2024_user_code_profile_library_v2.json')=='20febdf57851ab5e0045f4b42ebac584c96b787380693ca12d36b913fd03f961')
ck('V3 schema/census',resource.get('schema')=='IVANCALC.SIA2024.UserCodeProfileLibrary.v3' and resource.get('profileCount')==45 and resource.get('buildingTemplateCount')==20)
ck('V3 source + correction provenance',resource.get('sourceStatus')=='ExternalDependencyWithUserCorrections' and resource.get('correctionStatus')=='UserProvidedCorrection')
ck('provider consumes V3','SIA2024_USER_CODE_PROFILE_LIBRARY_V3' in lib and 'sia2024_user_code_profile_library_v3.json' in lib)
ck('provider freezes correction SHA','CorrectionSha256="e69e19c3388778ae198641f47ad71d9b5c23bf341b310b24ef38b01b1a5dccbd"' in lib)
ck('Hallenbad frozen-source total retained',abs(hallen.get('sourceTotalPercent',0)-95.0)<1e-12)
ck('Hallenbad corrected total 100',abs(hallen.get('totalPercent',0)-100.0)<1e-12)
ck('Hallenbad corrected composition exact',hactual==expected_h)
ck('Hallenbad correction visible in runtime contract','SourceTotalPercent' in lib and 'CorrectionNote' in lib and 'IsCorrected' in lib)
ck('Building Use Template reports correction','Correction: USER_PROVIDED' in mix and 'source total' in mix)
ck('correction overlay targets only Hallenbad',len(corrections.get('corrections',[]))==1 and corrections['corrections'][0].get('targetName')=='XII Hallenbad')
ck('typed process load contract','record EpbProcessLoadReference' in core and 'ConnectedElectricalPowerWm2' in core and 'ZoneSensibleHeatGainFraction' in core)
ck('typed ventilation requirement contract','record EpbVentilationRequirementReference' in core and 'Requirement evidence' in vent)
ck('SIA process follows appliance schedule','EpbProcessLoadScheduleKind.ApplianceSchedule' in lib and 'process_systems_power follows schedule_equipment' in lib)
ck('SIA process heat fraction explicitly zero','s.ProcessPowerWm2.Value,EpbProcessLoadScheduleKind.ApplianceSchedule,0d' in lib)
ck('process electrical hourly materialization','ProcessElectricalPowerWm2=processElectrical' in resolver and 'ProcessElectricalPowerWattsByZoneId' in mat)
ck('process electricity excluded from thermal gains','excluded from thermal gains unless explicitly owned' in mat and 'excluded from heat_gain_equipment' in lib)
ck('process electricity not wired into AT normative owner',not any('ProcessElectricalPowerWattsByZoneId' in p.read_text(encoding='utf-8',errors='ignore') for p in (R/'src/IVANCALC.Eaw.Normative.At2025').rglob('*.cs')))
ck('vent requirement not actual airflow','Requirement evidence only; not actual airflow.' in lib and 'MinimumVentilationRateLpsM2' not in lib[lib.find('return new EpbOccupancyOperatingProfile('):lib.find('};\n    }',lib.find('return new EpbOccupancyOperatingProfile('))])
ck('missing SIA airflow owner fails closed','has a use-profile ventilation requirement reference, but no actual airflow owner' in vent)
ck('Indoor Conditions exposes requirement diagnostic','actual airflow still requires an Airflow/System owner' in indoor)
ck('PLE4 focused gate includes Hallenbad and process cases',test.count('("')>=12 and 'TestHallenbadCorrection' in test and 'TestProcessNotHeat' in test and 'TestNoAirflowOwnerFailsClosed' in test)
ck('alpha29 census release',snap.get('release','').startswith('0.7.22-alpha.29-phase7.22-profile-library-expansion-ple4-native-rhino-hotfix5-zonegenerator-goo-namespace'))
ck('alpha29 census 129 components',snap.get('concreteComponentCount')==129 and len(snap.get('concreteComponentTypes',[]))==129)
ck('alpha29 census 2620 types',snap.get('assemblyTypeCount')==2620)
ck('cold-load prefers alpha29 census','profile_library_expansion_ple4_native_rhino_hotfix5_alpha29_monolithic_component_snapshot.json' in cold and 'var expectedPrefix = ple4Hotfix5' in cold)

eng=t('src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs')
mutable=eng[eng.index('private sealed class MutableZone'):eng.index('private sealed class MutableBoundary')]
ck('MutableZone owns SourceGroup','public string SourceGroup = string.Empty;' in mutable)
ck('explicit ZoneGroups propagate through MutableZone','string sourceGroup = i < request.ZoneGroups.Count' in eng and 'SourceGroup = sourceGroup,' in eng)
ck('ZoneRecord preserves MutableZone SourceGroup','SourceGroup = z.SourceGroup,' in eng)
env=t('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/EnvelopeAssignmentComponents.cs')
zone=t('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
ck('real GH namespace imported by envelope managers','using Grasshopper.Kernel.Attributes;' in env)
ck('real GH namespace imported by zone manager','using Grasshopper.Kernel.Attributes;' in zone)
ck('all reported GH_ComponentAttributes sites covered',env.count(':GH_ComponentAttributes')==2 and zone.count(':GH_ComponentAttributes')==1)

zg=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs')
ck('ZoneGenerator imports Goo namespace','using IVANCALC.Eaw.Grasshopper.Goo;' in zg)
ck('ZoneGenerator uses grouped-zone contracts',all(x in zg for x in ['EawZoneReference.From','new EawZoneSet','EawExplicitZoneGroup']))
# Native-only namespace audit: any native-only file referencing a Goo-declared Eaw type must import Goo.
import re
root_gh=R/'src/IVANCALC.Eaw.Grasshopper'
goo_names=set()
for gp in (root_gh/'Goo').glob('*.cs'):
    goo_names.update(re.findall(r'\b(?:class|record|struct|enum|interface)\s+(Eaw\w+)', gp.read_text(encoding='utf-8',errors='ignore')))
missing=[]
for fp in root_gh.rglob('*.cs'):
    fs=fp.read_text(encoding='utf-8',errors='ignore')
    if '#if !GRASSHOPPER_STUBS' not in fs or 'namespace IVANCALC.Eaw.Grasshopper.Goo' in fs: continue
    hits=[n for n in goo_names if re.search(r'\b'+re.escape(n)+r'\b',fs)]
    if hits and 'using IVANCALC.Eaw.Grasshopper.Goo;' not in fs: missing.append((str(fp.relative_to(R)),sorted(hits)))
ck('native-only Goo namespace audit clean',missing==[])

passed=sum(v for _,v in checks)
print(f'PROFILE LIBRARY EXPANSION PLE4 NATIVE RHINO HOTFIX5 ALPHA29 STATIC GATE: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
