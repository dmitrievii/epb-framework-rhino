#!/usr/bin/env python3
"""Conservative lexical Runtime inventory; symbols, not semantic call/dependency binding.
Usage: python runtime_inventory.py <source-root> <csv-out> <json-out>
"""
from pathlib import Path
import csv,json,re,sys,collections,hashlib

def owner(name):
 if any(x in name for x in ('SolarProtection','ContractRuntime','EquipmentProvenance','FrozenTopology')):
  return ('CONFIG_RESOLUTION_OR_GEOMETRY','Authored/frozen contract or provenance; not an independent physical executor')
 if any(x in name for x in ('ReportHarmonization','UiNormalization')):
  return ('NATIONAL_OR_REPORTING_BRIDGE','Report/UI transformation, not physical-hour execution')
 if 'IsoCoupled' in name:
  return ('COUPLED_HOURLY_OR_LEDGER','ISO physical coupling requires an atomic energy-ownership review')
 if any(x in name for x in ('Authoring','Preset','MaterialLibrary','PhysicalSystemLibrary','PhysicalSystemEditor','PhysicalSystemCustomization','ZoneAssignment','Catalog','StaticPhysicalSystemResolver')):
  return ('AUTHORING_OR_FROZEN_CONFIG','Frozen model/authoring boundary; do not bypass Zone Manager')
 if any(x in name for x in ('H505x','H5050','H5056','Oib','Monthly','National','Posting')):
  return ('NATIONAL_OR_REPORTING_BRIDGE','Month/reporting adaptation must not replace verified physical hourly energy')
 if name.startswith('StageJ') or any(x in name for x in ('Ventilation','Ahu','Cooling','Humid')):
  return ('VENTILATION_SYSTEM_COUPLING','Control, device and source allocation; preserve energy ownership')
 if name.startswith('WP21') or name.startswith('Stage72') or any(x in name for x in ('Transaction','Ownership','Audit','Closure','SourceChain','SourceExact','Unified','Coupling','Bridge','Calculate','Feedback','Ledger','Dispatch','Circuit')):
  return ('COUPLED_HOURLY_OR_LEDGER','Transactions/orchestration dependent on energy ownership; atomic review required')
 if any(x in name for x in ('Resolver','Library','Factory','Providers','Identity','Controls','Inputs','Shading')):
  return ('CONFIG_RESOLUTION_OR_GEOMETRY','External authoring or parameter resolution; not independently movable')
 return ('PHYSICAL_CANDIDATE_REVIEW','May contain physics; migration deferred until isolated dependency/DTO proof')

def main(root,output_csv,output_json):
 r=Path(root)/'src/IVANCALC.Eaw.Grasshopper/Runtime';names={p.stem:p for p in r.glob('*.cs') if p.stem.startswith(('Stage','WP'))}
 migrated={
 'StageGSystemSetIdentity':'B','Stage6C6StorageIdentity':'B',
 'StageGHeatGenerationCapacityResolver':'B','StageGUniversalMonthlyAllocationRuntime':'B',
 'StageGEn15316Part48NativeHourlyRuntime':'B',
 'StageGEn15316C3SharedHydraulicsRuntime':'C','StageGEn15316AnnexC4PhysicalRuntime':'C',
 'StageHUniversalHourlyGenerationRuntime':'C',
 'StageGEn15316Part4BoilerPhysicalRuntime':'D','StageGEn15316Part42HeatPumpNumericalRuntime':'D',
 'Stage6C6En15316Part5StorageRuntime':'D','StageHDhwDrawResolutionRuntime':'D',
 'StageGEn15316Part2AuxiliaryRuntime':'D',
 'StageHPhysicalStorageRuntime':'E','StageHFiniteHeatExchangerRuntime':'E','StageHTankInTankRuntime':'E',
 }
 rows=[]; edges=[]
 for name,p in sorted(names.items()):
  t=p.read_text();tbytes=p.read_bytes()
  category,rationale=owner(name)
  if name in migrated:category='MIGRATED_COMPAT_FACADE';rationale='Public compatibility boundary retained; physical/helper implementation in canonical namespace, Batch '+migrated[name]
  refs=sorted(n for n in names if n!=name and re.search(r'\b'+re.escape(n)+r'\b',t))
  edges.extend({'from':name,'to':ref} for ref in refs)
  rows.append({'legacy_type':name,'source_file':str(p.relative_to(root)),
               'status':category,'rationale':rationale,'batch':migrated.get(name,''),
               'lines':len(t.splitlines()),'sha256':hashlib.sha256(tbytes).hexdigest(),
               'lexical_historical_class_references':len(refs),
               'public_method_decl_lines':len(re.findall(r'(?m)^\s*public static\s+(?!class)',t)),
               'physical_review_required':category=='PHYSICAL_CANDIDATE_REVIEW',
               'native_gh_qualified':False})
 with open(output_csv,'w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
 counts=dict(collections.Counter(r['status'] for r in rows))
 result={'scope':'Only 106 Runtime root filenames with Stage*/WP*; lexical evidence, NOT full semantic type/call graph',
         'historical_count':len(rows),'status_counts':counts,'migrated_aliases_within_scope':len(set(names)&set(migrated)),
         'migration_note':'Classified preserved historical names are not blanket-approved for deletion',
         'reference_edges_lexical':len(edges),'edges':edges,
         'remaining_physical_review_names':[r['legacy_type'] for r in rows if r['physical_review_required']],
         'ownership_architecture':['ZoneManager is sole static editor','Frozen Model','Hourly physical coupled Calculate','Single physical energy ledger','Derived national H505x assessment']}
 Path(output_json).write_text(json.dumps(result,indent=2)+'\n')
 print('RUNTIME INVENTORY',len(rows),counts,'lexical edges',len(edges))
if __name__=='__main__':
 if len(sys.argv)!=4:raise SystemExit(__doc__)
 main(*sys.argv[1:])
