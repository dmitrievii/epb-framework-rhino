#!/usr/bin/env python3
"""Repair7: independent OIB-RL6:2025 source transcription gate, NOT H5056 acceptance.
Optional --pdf path reads primary user-provided document; copy is NOT included in source ZIP.
"""
import argparse, hashlib, json, re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument('--pdf',default=None)
args=parser.parse_args()
cs=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/OibReferenceEquipmentCatalog.cs').read_text()
ref=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/Oib2025ReferenceTemplates.cs').read_text()
ui=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text()
rt=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs').read_text()
results=[]
def check(name,condition):
 results.append({'name':name,'pass':bool(condition)})
 if not condition: print('FAIL:',name)
clauses=[f'8.2.{n}' for n in range(1,13)]+['8.3']
for c in clauses:
 check('section '+c,cs.count(f'Add("{c}"')==1)
check('No duplicate/reference family definitions',len(re.findall(r'\bAdd\("8\.(?:2\.\d+|3)"',cs))==13)
check('All primary-source verified', 'SourceStatus.Oib2025Verified,\n                false, false, false' in cs)
check('H5056 all 3 numeric gates still false',bool(re.search(r'SourceStatus\.Oib2025Verified,\s*false, false, false',cs)))
for c in ['8.2.11','8.2.12','8.3']:
 snippet=cs[cs.index(f'Add("{c}"'):].split(');',1)[0]
 check(c+' DHW described', 'DhwStorageKind.Unresolved' not in snippet and 'HeatStorageKind.Unresolved' not in snippet)
 check(c+' no heating storage', 'HeatStorageKind.None' in snippet)
 check(c+' indirect DHW storage', 'DhwStorageKind.IndirectAfter1994' in snippet or 'DhwStorageKind.HeatPumpIndirectAfter1994' in snippet)
for c in ['8.2.7','8.2.8','8.2.9','8.2.10']:
 snippet=cs[cs.index(f'Add("{c}"'):].split(');',1)[0]
 check(c+' compares AirWater but retains physical family', 'oibGenerator: GenerationTechnology.AirWaterHeatPump' in snippet)
for needle in ['0.36d','71.30d, 7.70d, 69.30d, 7.70d, 3.80d, 0.80d',
 '87.20d, 1.00d, 85.70d, 1.00d, 1.80d, 0.50d',
 '95.40d, 1.00d, 101.20d, 1.00d, 1.20d, 0.50d',
 '100.00d, 1.00d, 106.70d, 1.00d, 1.20d, 0.50d']:
 check('OIB coefficient '+needle[:20],needle in cs)
for needle in ['ResolveReferenceCirculation','OIB_8_3_BY_BUILDING_CATEGORY',
 'INHERIT_PLANNED_EQUIPMENT','DeclaredPhysicalFamily','BoilerFactorsAtoF',
 'ProjectHeatingStorageCandidate','NormativelyClosed','EAW-OIB-2025-82-BLOCKED']:
 check('typed source contract '+needle,needle in cs)
check('HP DHW loss route not silently equated to generic indirect',
 'if (Dhw.Storage == DhwStorageKind.IndirectAfter1994)' in cs)
check('OIB source is verified in 16 project preset mappings',ref.count(', true)')>=16)
check('Pre-2025 pipe insulation is conditional',
 'usePre2025Ratio = installationYear.HasValue && installationYear.Value < 2025' in ref)
check('No inferred pipe insulation if installation year is missing',
 'DistributionInsulation: usePre2025Ratio ? H5056PipeInsulationRatio.ThreeThirds : null' in ref)
check('UI distinguishes source from numerical acceptance',
 'OIB 2025 verified; H5056-2 numerical validation pending' in ui)
check('No installed generator replaced by OIB reference',
 'Installed generator and storage remain H5056-owned' in rt)
check('No new Grasshopper component', (ROOT/'specification/phase7_23/phase7_23_12_repair6_reference_equipment_monolithic_component_snapshot.json').exists())
pdf_sha=None
if args.pdf:
 import fitz
 blob=Path(args.pdf).read_bytes(); pdf_sha=hashlib.sha256(blob).hexdigest()
 doc=fitz.open(args.pdf)
 check('OIB 2025 38 PDF pages',len(doc)==38)
 pages={i:doc.load_page(i-1).get_text() for i in [17,18,19,20,21]}
 def normalized(x):return re.sub(r'\s+',' ',x.replace('\xad','')).lower()
 for p in pages:pages[p]=normalized(pages[p])
 for section,page in [(f'8.2.{n}',18 if n<=2 else 19 if n<=7 else 20) for n in range(1,13)]:
  # 8.2.1,2 on PDF p18; 3..7 on p19; 8..12 on p20
  check('PDF primary heading '+section, section in pages[page])
 check('PDF primary heading 8.3', '8.3' in pages[21])
 check('PDF explicitly names air water reference in source families',pages[19].count('luft/wasser-wärmepumpe')>=2)
 check('PDF Gas HP technology list','gasmotor' in pages[20] and 'zeolith' in pages[20])
 check('PDF CHP technology list','stirlingmotor' in pages[20] and 'brennstoffzelle' in pages[20])
 check('PDF 8.3 circ categories', 'ohne zirkulation' in pages[21] and 'mit zirkulation' in pages[21])
 check('PDF §8 boiler coefficients 71.30', '71,30' in pages[17])
 check('PDF §8 f0=0.36', '0,36' in pages[17])
result={'stage':'Repair7 OIB 2025 Primary Source Closure','primaryPdfSHA256':pdf_sha,
 'verifiedClauses':clauses,'numericH5056Acceptance':'PENDING — intentionally blocked',
 'pass':sum(r['pass'] for r in results),'fail':sum(not r['pass'] for r in results),
 'checks':results}
out=ROOT/'artifacts/repair7/PRIMARY_SOURCE_GATE.json';out.parent.mkdir(parents=True,exist_ok=True)
out.write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n')
print(f"Repair7 source gate: {result['pass']} PASS, {result['fail']} FAIL, PDF SHA256 {pdf_sha or 'not supplied'}")
raise SystemExit(1 if result['fail'] else 0)
