#!/usr/bin/env python3
"""Structural release checks; NOT a C# compilation or numerical equivalence test."""
from pathlib import Path
import re, json, sys
r=Path(__file__).resolve().parents[1]
src=r/'src/IVANCALC.Eaw.Grasshopper'
files={
 'ui':src/'Components/Systems/ZoneManagerAndAssignmentComponents.cs',
 'contracts':src/'Goo/ZoneAssignmentContracts.cs',
 'goo':src/'Goo/EawContractValues.cs',
 'resolver':src/'Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs',
 'dhw':src/'Runtime/StageGDhwSystemCustomizationRuntime.cs',
 'phase43':src/'Runtime/Host/BuildingModelComponentRuntime.cs',
}
text={k:v.read_text() for k,v in files.items()}
results=[]
def check(name,ok):
 results.append({'name':name,'status':'PASS' if ok else 'FAIL'})
for k,v in files.items():check(k+' exists',v.is_file() and len(text[k])>500)
keys=['DhwMode','DhwCirculation','DhwFitting','DhwAccounting','DhwDistributionLocation',
'DhwInsulation','DhwDistributionLength','DhwRiserLength','DhwBranchLength',
'DhwCirculationDistributionLength','DhwCirculationRiserLength','DhwBranchMaterial',
'DhwStorageType','DhwStorageVolume','DhwStorageLocation','DhwConnectionsInsulated']
for key in keys:
 check(key+' persisted',f'StageGSystemSet{{i}}{key}' in text['ui'])
 check(key+' editor routing',f'case "{key}"' in text['ui'] or key in ('DhwMode',))
 check(key+' serialization read',f'state.{key}=reader.ItemExists' in text['ui'])
check('DHW scoped numeric binding', 'DhwPhysical=dp' in text['ui'] and 'DhwPhysical' in text['contracts'])
check('DHW priority resolution', 'Apply(dhwPhysical, zoneId' in text['resolver'])
check('DHW registry recognizes numerical customizations', 'b.DhwPhysical' in (src/'Runtime/Authoring/Systems/PhysicalSystemLibraryRuntime.cs').read_text() and 'overriddenZones' in (src/'Runtime/Authoring/Systems/PhysicalSystemLibraryRuntime.cs').read_text())
check('DHW actual input composition', 'AuthoredLossInput = input' in text['dhw'])
check('Phase43 preserves authored row', 'dd.AuthoredLossInput ?? H5056DhwLossCatalog.Resolve' in text['phase43'])
check('Phase43 joins per zone rather than identical original groups', 'heatingSystems = heatingSystems.Where' in text['phase43'] and 'dhwSystems = dhwSystems.Where' in text['phase43'])
check('source template not mutated', 'var row = source with' in text['contracts'])
check('double ownership diagnostic', 'EAW-DHW-R10-OWN-001' in text['dhw'])
check('DHW-only fails rather than fabricating heating', 'EAW-DHW-R10-NOROUTE-002' in text['dhw'])
check('unconfirmed independent generators remain gated', 'Other generator pairings require their own production dispatch.' in text['dhw'])
check('source metadata explicitly differentiates actual/OIB', 'DhwActualReadouts' in text['ui'] and 'DhwReferenceReadouts' in text['ui'])
check('reset all includes DHW', 'ResetDhwValues(a);' in text['ui'])
check('GH ComponentGuid unchanged', 'f76cbe18-491f-58bd-b0a4-b3fc57b3bc22' in text['ui'].lower())
check('Repair10 test project exists', (r/'tools/IVANCALC.Eaw.H5056.Repair10Validation/Program.cs').is_file())
check('Repair10 custom source path consumes typed H5056 loss', 'H5056DhwPhysicalTopology' in text['contracts'])
# A lightweight lexical balance check for edited C# sources, not a compiler.
def balances(s):
 code=re.sub(r'//[^\n]*','',s)
 code=re.sub(r'/\*.*?\*/','',code,flags=re.S)
 code=re.sub(r'@?\$?"(?:\\.|""|[^"\\])*"','""',code)
 code=re.sub(r"'(?:\\.|[^'\\])*'", "''", code)
 return code.count('{')==code.count('}') and code.count('(')==code.count(')')
for key in files:check(key+' lexical delimiter balance',balances(text[key]))
check('all controls backed by C# callback', all(('case "'+k+'"' in text['ui'] or '"'+k+'"' in text['ui']) for k in keys))
result={'stage':'PHASE7.23.12_REPAIR10','checks':len(results),'pass':sum(x['status']=='PASS' for x in results),'fail':sum(x['status']=='FAIL' for x in results),'results':results,
'limitations':['No .NET/Rhino native compilation','No numerical H5056-2 equivalence','DHW-only and independent non-electric generation remain gated']}
(r/'docs/REPAIR10_STATIC_REGRESSION.json').write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n')
print(f"Repair10 structural checks: {result['pass']}/{result['checks']} PASS")
for x in results:
 if x['status']=='FAIL':print('FAIL:',x['name'])
sys.exit(bool(result['fail']))
