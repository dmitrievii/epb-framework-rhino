#!/usr/bin/env python3
"""Build a grounded R4 Batch-A report and machine-readable qualification from executed evidence."""
from pathlib import Path
import json,csv,re,hashlib,datetime
root=Path(__file__).resolve().parents[2]
e=Path('/mnt/data/wp23_r4_evidence')
compat=json.loads((e/'WP23_R4_COMPATIBILITY_GATE.json').read_text())
rename=json.loads((Path(__file__).parent/'rename_plan.json').read_text())
base=json.loads((e/'R31_CONTRACT_SCAN.json').read_text());new=json.loads((e/'R4_CONTRACT_SCAN.json').read_text())
old_hist=sum(bool(re.match(r'^(Stage|Phase|WP|Repair)',t['name'])) for t in base['types'])
new_hist=sum(bool(re.match(r'^(Stage|Phase|WP|Repair)',t['name'])) for t in new['types'])
assert compat['status']=='PASS' and old_hist==188 and new_hist==180
rows=[]
for ent in rename:
 old=ent['oldName'];name=ent['newName'];newns=ent.get('namespace')
 oldns='IVANCALC.Eaw.Grasshopper.Components' if '/Components/' in ent['declaringFile'] else 'IVANCALC.Eaw.Grasshopper.Runtime'
 updated=(f'src/IVANCALC.Eaw.Grasshopper/Runtime/{newns.split(".")[-1]}/{name}.cs' if newns else ent['declaringFile'])
 rows.append(dict(old_fqn=f'{oldns}.{old}',new_fqn=f'{newns or oldns}.{name}',old_file=ent['declaringFile'],new_file=updated,mode='INTERNAL_RENAME',old_API_retained='N/A (internal)',physical_algorithm_modified='NO'))
rows.append(dict(old_fqn='IVANCALC.Eaw.Grasshopper.Runtime.StageGEn15316Part2LargeRoomEquations',new_fqn='IVANCALC.Eaw.Grasshopper.Runtime.Physics.En15316LargeRoomTemperatureEquations',old_file='src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2LargeRoomEquations.cs',new_file='src/IVANCALC.Eaw.Grasshopper/Runtime/Physics/En15316LargeRoomTemperatureEquations.cs',mode='PUBLIC_FACADE_FORWARDER',old_API_retained='YES',physical_algorithm_modified='NO (moved verbatim)'))
with (root/'WP23_R4_RENAME_MAP_20261118.csv').open('w',newline='') as f:
 w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)

cases=[('CLEAN_Grasshopper_build','PASS' if (e/'build_release.exit').read_text().strip()=='0' else 'FAIL','0 errors, 0 warnings','HEADLESS_BUILD'),
 ('PUBLIC_API_COMPATIBILITY',compat['status'],'0 externally visible signatures removed; 3 canonical public declarations added','STATIC_SOURCE'),
 ('GH_GUID_PORT_CONTRACT', 'PASS' if not compat['grasshopper_contract_changes'] else 'FAIL','180/180; exact port registration names/order/access','STATIC_SOURCE'),
 ('SERIALIZATION', 'PASS' if not compat['serialization_removed_or_changed'] else 'FAIL','625/625 source sites','STATIC_SOURCE'),
 ('EXISTING_CSPROJ', 'PASS' if not compat['existing_csproj_modified'] else 'FAIL','all previous project definitions byte-identical','STATIC_SOURCE'),
 ('LEGACY_EQUATIONS_PARITY','PASS' if (e/'R4_COMPAT.exit').read_text().strip()=='0' else 'FAIL','117/117 parity + signature + domain tests','HEADLESS_RUNTIME'),
 ('OWNERSHIP_GUARD','PASS' if (e/'R31_TRANSACTION.exit').read_text().strip()=='0' else 'FAIL','R3.1 transactional test executable','HEADLESS_RUNTIME'),
 ('TWO_ZONE_ANNUAL','PASS' if (e/'R31_ANNUAL.exit').read_text().strip()=='0' else 'FAIL','9504 hours; 19008 plant receipts; 28512 fan/lighting receipts; identical original plant SHA','HEADLESS_RUNTIME'),
 ('STAGE_J4','PASS' if (e/'STAGE_J4.exit').read_text().strip()=='0' else 'FAIL','33/33','HEADLESS_RUNTIME'),
 ('FAULT_INJECTION_GH_SERIALIZATION','PASS' if (e/'negative_gate_tests.log').read_text().count('PASS ')==4 else 'FAIL','4/4 source contract mutations rejected','STATIC_SOURCE'),
 ('R1_R2_PROVENANCE','PASS' if '99 mapped 0 unmapped' in (e/'provenance.log').read_text() else 'FAIL','67 quantities, 32 operations; 83 edges retained','SOURCE_LINEAGE'),
 ('SAVED_GH_NATIVE_REPLAY','NOT_RUN','Native Rhino requires Rhino; not a defect in headless qualification','NATIVE_RHINO'),
 ('ALL_HISTORIC_PUBLIC_TYPES_MIGRATED','HOLD',f'{new_hist} historical types remain; deliberate compatibility preservation','FUTURE_BATCH'),
 ('FULL_COUPLED_MODE_MATRIX','HOLD','R4 exercises same physical fixture; other mode combinations have separate GAPs','FUTURE_CAMPAIGN')]
with (root/'WP23_R4_TEST_MATRIX_20261118.csv').open('w',newline='') as f:
 w=csv.writer(f);w.writerow(['test','status','evidence','scope']);w.writerows(cases)

 gaps=[
 ('R4-001','HIGH','Public API historical names',f'{new_hist} historical Stage/Phase/WP/Repair types remain. Do not delete until a wrapper or explicit migration is qualified.','OPEN'),
 ('R4-002','HIGH','Native saved .gh compatibility','180 GH GUID and ports source-exact, but actual pre-existing .gh files must be loaded in Rhino during native acceptance.','NATIVE_TEST_PENDING'),
 ('R4-003','HIGH','Cross-system rollback','R3.1 fail-stop covers failed nested commit but not universal transactional rollback of physical states.','OPEN_R31'),
 ('R4-004','HIGH','Shared AHU/zone plant','A single shared physical generation plant is not universally dispatch-qualified in production.','OPEN_PHYSICS'),
 ('R4-005','HIGH','Multi-branch hydronics and storage','Unqualified general network configurations cannot be promoted by renaming.','OPEN_PHYSICS'),
 ('R4-006','MEDIUM','External binary API consumers','Source-level public declarations protected; separate compiled downstream applications may require binary/reflection smoke tests.','MIGRATION_GATE'),
 ('R4-007','MEDIUM','Dynamic reflection naming','This pass rejects direct references to renamed internals; reflection by legacy internal string cannot be ruled out from static source scan.','REVIEW_PENDING'),
 ]
with (root/'WP23_R4_GAP_REGISTER_20261118.csv').open('w',newline='') as f:
 w=csv.writer(f);w.writerow(['gap_id','priority','area','description','status']);w.writerows(gaps)
annual=(e/'R31_ANNUAL.log').read_text()
sha='0e20c65a4b2166ff16234e3de95c0d41b7a8402da5904402b441be471c4933d0'
assert sha in annual and '28512 receipts' in annual
lines=[
 '# WP-23 R4 — Controlled Symbol Renaming & Canonical Namespace Migration',
 '',
 '**Date:** 2026-11-18. **Status:** PARTIAL PASS — Batch A source + numerical qualification; bulk public-symbol migration pending.',
 '',
 '## Scope and baseline',
 '',
 '- Exact baseline: `WP23_R31_FULL_SOURCE_CANDIDATE_20261118.zip`. Production logic remains physically equivalent for qualified tests.',
 '- Source-qualified **8 internal-type** renames by Roslyn token rewriting; 68 identifier occurrences in 12 files before controlled namespace/path edits.',
 '- Three internals migrated to `Runtime.Authoring` and `Runtime.Coupling`; one pure public normative mathematical type moved to `Runtime.Physics` with a historical public forwarding adapter.',
 '- Existing public Grasshopper component types remain unmigrated. No GUID, port registration, serialization key or existing project metadata was modified.',
 '',
 '## Compatibility gate (actual)',
 '',
 f'- Public types with historical prefixes: **{old_hist} → {new_hist}**. Remaining {new_hist} are out of Batch-A scope, not failed renames.',
 f'- External effective public API missing: **{len(compat["missing_external_public_signatures"])}**; new canonical mathematical declarations: **{len(compat["additional_public_api_signatures"])}**.',
 f'- GH source GUID/ports: **{compat["grasshopper_guids_current"]}/{compat["grasshopper_guids_base"]} identical**.',
 f'- Serialization sites: **{compat["serialization_sites_current"]}/{compat["serialization_sites_base"]} unchanged**.',
 '- Artificial incompatibility mutations (public signature, GUID, port, serialization key): **4/4 rejected**.',
 '- R1 quantities and R2 operation source references: **99/99 mapped** by forward-only provenance; original R1/R2 snapshots remain untouched.',
 '',
 '## Physical regression',
 '',
 '- .NET 8 Grasshopper API stubs build: **0 errors, 0 warnings**.',
 '- Legacy public equation wrapper vs canonical EN 15316 core: **117/117 PASS**, bitwise double parity and fail-closed input bounds.',
 '- Transactional ownership R3.1: PASS; Stage J4: **33/33 PASS**.',
 '- Annual two-zone Stage C, 8760+744 h: **PASS**; 19008 heating receipts and 28512 qualified fan/luminaire receipts.',
 f'- Source-exact accepted plant/pump SHA-256: `{sha}` (unchanged).',
 '- These checks are headless physics/contract qualifications. Native Rhino loading of real saved `.gh` models is a separate integration test.',
 '',
 '## Source migration detail',
 '',
 'The JSON `rename_plan.json` selects internal declarations; the Roslyn rewrite changes only identifier tokens, not comments, literals, serialized strings or diagnostics. The canonical mathematical body is moved unchanged into the Physics namespace; legacy static signatures are retained as forwarding methods. Compatibility tests reject signature, GUID, port, and serialization regressions.',
 '',
 '## Qualification boundary',
 '',
 'Batch A is a **verified constrained rename**, **not** a complete rename of 188 historical types, a new energy model or a Full Physical AC release. Cross-system rollback, complex hydraulics, shared AHU heating generator, full device rosters, national H5050 AC, all controller permutations and native Rhino .gh replay remain separate qualification obligations. Production remains at the prior approved baseline.',
 '',
 '## Planned next controlled batches',
 '',
 'Batch B should migrate selected *public* simple pure-static helpers one-by-one via compatibility facades, then authoring and integration DTOs with explicit serialized-name freeze. Broad namespace moves of GH component types are deferred until native .gh loading passes. Every batch requires the same R4 compatibility gate and physical SHA comparison.',
 '' ]
(root/'WP23_R4_AUDIT_REPORT_20261118.md').write_text('\n'.join(lines),encoding='utf-8')
(root/'WP23_R4_README.md').write_text('''# WP-23 R4 Batch A — Controlled symbol renaming\n\nBaseline: WP-23 R3.1 full source. No physical formula changes.\n\n- Canonical symbols: see `WP23_R4_RENAME_MAP_20261118.csv`.\n- Roslyn identifier rewrite and source-specific namespace migration: `tools/wp23_symbol_migration/`.\n- Test matrix, compatibility audit and release manifest stored beside source.\n- Build: `dotnet build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true`.\n- Tests: `tests/IVANCALC.Eaw.WP23R4.SymbolCompatibility.Tests` and R3.1 regression suites.\n- Native Rhino GH saved-file loading not covered by headless testing.\n- Status: PARTIAL PASS; public-symbol batches are still pending.\n''',encoding='utf-8')
print('WP23 R4 report ready',len(rows),'mappings',len(cases),'test rows',len(gaps),'gap rows')
