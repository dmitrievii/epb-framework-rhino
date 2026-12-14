from pathlib import Path
import json,sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,cond):
    checks.append((name,bool(cond))); print(('PASS ' if cond else 'FAIL ')+name)
def t(p): return (R/p).read_text(encoding='utf-8')
cs=t('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
eng=t('src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs')
cold=t('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
snap=json.loads(t('specification/phase7_22/profile_library_expansion_ple4_native_rhino_hotfix1_alpha25_monolithic_component_snapshot.json'))
ck('alpha25 version','<Version>0.7.22-alpha.25</Version>' in cs and '<FileVersion>0.7.22.25</FileVersion>' in cs)
ck('alpha25 release identity','0.7.22-alpha.25-phase7.22-profile-library-expansion-ple4-native-rhino-hotfix1+AT2025+SIA2024' in cs)
ck('native Rhino SDK frozen','<RhinoSdkPackageVersion>8.33.26188.13001</RhinoSdkPackageVersion>' in cs)
mutable=eng[eng.index('private sealed class MutableZone'):eng.index('private sealed class MutableBoundary')]
ck('MutableZone owns SourceGroup','public string SourceGroup = string.Empty;' in mutable)
ck('explicit zone reads ZoneGroups','string sourceGroup = i < request.ZoneGroups.Count' in eng)
ck('explicit zone writes MutableZone.SourceGroup','SourceGroup = sourceGroup,' in eng)
ck('snapshot writes ZoneRecord.SourceGroup','SourceGroup = z.SourceGroup,' in eng)
ck('automatic zones retain empty default','Automatic = true' in eng and 'public string SourceGroup = string.Empty;' in mutable)
ck('alpha25 census release',snap.get('release','').startswith('0.7.22-alpha.25-phase7.22-profile-library-expansion-ple4-native-rhino-hotfix1'))
ck('alpha25 census unchanged component count',snap.get('concreteComponentCount')==129 and len(snap.get('concreteComponentTypes',[]))==129)
ck('alpha25 census unchanged type count',snap.get('assemblyTypeCount')==2620)
ck('cold-load prefers alpha25 census','profile_library_expansion_ple4_native_rhino_hotfix1_alpha25_monolithic_component_snapshot.json' in cold and 'var expectedPrefix = ple4Hotfix1' in cold)
ck('old alpha24 census retained',(R/'specification/phase7_22/profile_library_expansion_ple4_alpha24_monolithic_component_snapshot.json').exists())
passed=sum(v for _,v in checks)
print(f'PLE4 NATIVE RHINO HOTFIX1 STATIC GATE: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
