from pathlib import Path
import re, sys

ROOT=Path(__file__).resolve().parents[1]
COMP=ROOT/'src/IVANCALC.Eaw.Grasshopper/Components'
SUP=ROOT/'src/IVANCALC.Eaw.Grasshopper/Support'
ART=ROOT/'artifacts'/'gha-v050-static-audit.txt'
checks=[]

def add(name, ok, detail=''):
    checks.append((name, bool(ok), detail))

def text(path):
    return path.read_text(encoding='utf-8')

expected_public={
 'EawCalculateComponent.cs','EawDhwRecoverableComponent.cs','EawLightingComponent.cs','EawLocationComponent.cs',
 'EawOpaqueElementComponent.cs','EawProjectComponent.cs','EawReportComponent.cs','EawThermalBridgeComponent.cs',
 'EawVentilationComponent.cs','EawWindowComponent.cs','EawZoneComponent.cs'}
for f in expected_public:
    p=COMP/f; add(f+' exists',p.exists());
    if p.exists(): add(f+' public', 'GH_Exposure.primary' in text(p))
for f in ['EawLinearBridgeComponent.cs','EawPointBridgeComponent.cs','EawOpaqueTableComponent.cs','EawWindowTableComponent.cs']:
    p=COMP/f; add(f+' hidden',p.exists() and 'GH_Exposure.hidden' in text(p))
add('old EAW Audit stage file removed', not (COMP/'EawAuditStageComponents.cs').exists())
all_cs='\n'.join(text(p) for p in COMP.glob('*.cs'))
add('no public EAW Audit category', '"EAW Audit"' not in all_cs)

calc=text(COMP/'EawCalculateComponent.cs')
for wanted in ['"Project"','"Thermal Bridge Method"','"Run Calculation"']:
    add('Complete input '+wanted, wanted in calc)
for banned in ['Climate Basis','Negative Linear Bridge Treatment','Heating Transmission Sign Handling','Reversed-Flow Gain Handling','Lighting Room-Load Formula','Internal Gain Basis','Cooling Balance Sign Handling','Zero Gain/Loss Ratio Handling']:
    add('Complete removes '+banned, banned not in calc)
add('Complete in EAW Input', '"IVANCALC", "EAW Input"' in calc)
add('Simplified bridge C=.75', 'TemporaryPercentageDefault' in calc and '0.75' in calc)
add('Catalogue 1.25 rejected publicly', 'CataloguePercentageDefault' in calc)

loc=text(COMP/'EawLocationComponent.cs')
add('Location has KGNR', '"KGNR"' in loc)
add('Location has Climate Basis', '"Climate Basis"' in loc)
add('Location no Federal State input', 'AddTextParameter("Federal State"' not in loc)
add('Location fixed legal edition', 'OIB-Richtlinie 6:2025' in loc)

zone=text(COMP/'EawZoneComponent.cs')
add('Zone dwelling units', '"Dwelling Units"' in zone)
add('Zone conditioned NGF', '"Conditioned Net Floor Area"' in zone)
add('Zone no lighting energy input', 'Lighting Energy' not in zone)
add('Zone mass report fBW', 'fBW' in zone)

opaque=text(COMP/'EawOpaqueElementComponent.cs')
for s in ['Construction Type','Boundary / Connection','Opaque Solar Source','Tables16To17','Declared ZON','Declared fop']:
    add('Opaque '+s, s in opaque)
add('Opaque no surface type selector', 'Opaque Solar Surface Type' not in opaque)

win=text(COMP/'EawWindowComponent.cs')
for s in ['Typology','Window Type','Permanent Shading Source','Tables12To14','Movable Shading Control','Shading Type','Shading Subcategory','Shading Colour','Declared U-Value','Declared g-Value','Declared gTot']:
    add('Window '+s, s in win)
add('Window Table15 catalogue', 'WindowNormativeCatalog' in win)
add('Window Table19/20 catalogue', 'ShadingNormativeCatalog' in win)

bridge=text(COMP/'EawThermalBridgeComponent.cs')
for s in ['Bridge Kind','Value Source','NormativeTable','Calculated','ThermalBridgeNormativeCatalog']:
    add('Bridge '+s, s in bridge)
add('Bridge no conductance output', 'Conductance Contribution' not in bridge)

vent=text(COMP/'EawVentilationComponent.cs')
for s in ['DeclaredResidential','DeclaredNonResidential','RLT Heating ACH','RLT Cooling ACH','Ground Heat Exchanger','Heat-Recovery Duct Factor']:
    add('Ventilation '+s, s in vent)
add('Ventilation n50 auto slider .6..1.5', bool(re.search(r'Slider\(this, doc, "Air Tightness n50".*?0\.6m,\s*1\.5m',vent,re.S)))
add('Ventilation EAW-VNT-CALC-012 guard', 'EAW-VNT-CALC-012' in vent)

proj=text(COMP/'EawProjectComponent.cs')
for banned in ['Assessment Type','Conditioned Storeys','Input SHA-256','Inferred Building Category']:
    add('Project removes '+banned, banned not in proj)
for s in ['"Lighting"','"DHW Recoverable"','ReferenceFloorAreaBasis.ConditionedNetFloorArea','dwellingUnits = zones.Sum']:
    add('Project '+s, s in proj)

light=text(COMP/'EawLightingComponent.cs')
for s in ['BelEB','Luminaire Type','Exhaust Air Path','Specific Airflow','B8110LightingRoomLoadFactorCatalog']:
    add('Lighting '+s,s in light)

dhw=text(COMP/'EawDhwRecoverableComponent.cs')
add('DHW monthly typed transfer','ZoneExternalBalanceTransfer' in dhw and 'Monthly' in dhw)

report=text(COMP/'EawReportComponent.cs')
add('single report in main EAW menu','"IVANCALC", "EAW"' in report)
add('report project/full choices','"Project"' in report and '"Full"' in report)

pipe=text(SUP/'B8110PipelineRunner.cs')
for s in ['SignedEquationAllMonths','PrintedSignedEquationTerm','PrintedDenominator','ScenarioAdjusted','Iso52016Reconciled','RejectUndefined']:
    add('Production policy '+s,s in pipe)
add('RLT transfer injected','nonResidentialRltTransfers: input.RltTransfers' in pipe)

props=text(ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
add('version 0.5.0-beta.1','<Version>0.5.0-beta.1</Version>' in props)
add('OIB RL6 informational version','OIB-RL6-2025' in props)

build = text(ROOT/'scripts/BUILD_GHA.bat')
install = text(ROOT/'scripts/INSTALL_GHA.bat')
stage = text(ROOT/'scripts/STAGE_GHA_PAYLOAD.ps1')
launcher = text(ROOT/'build.bat')
distreadme = text(ROOT/'dist/README.txt')
for name, body in [('BUILD_GHA', build), ('INSTALL_GHA', install), ('STAGE_GHA_PAYLOAD', stage), ('build launcher', launcher), ('dist README', distreadme)]:
    add(name+' version 0.5.0-beta.1', '0.5.0-beta.1' in body and '0.4.0-beta.6' not in body)
add('validation Grasshopper guide exists', (ROOT/'VALIDATION_GRASSHOPPER_INPUTS_v0.5.0-beta.1.md').exists())
add('validation component input CSV exists', (ROOT/'validation/grasshopper-v0.5.0-beta.1/component-inputs.csv').exists())

# catalog sanity
wcat=text(SUP/'WindowNormativeCatalog.cs')
entries=len(re.findall(r'new\("[A-I]\d\d"',wcat))
add('Table15 catalogue substantial',entries>=45,f'entries={entries}')
tbcat=text(SUP/'ThermalBridgeNormativeCatalog.cs')
add('Table2 defaults present','0.60' in tbcat and '0.50' in tbcat and '0.70' in tbcat)
add('Table3 defaults present','0.10' in tbcat and '0.20' in tbcat)
shcat=text(SUP/'ShadingNormativeCatalog.cs')
add('Tables19/20 branches','Table 19' in shcat and 'Table 20' in shcat and 'uValue <= 1.5' in shcat)

ok=all(x[1] for x in checks)
lines=[(('PASS' if ok else 'FAIL')+' — IVANCALC EAW v0.5.0-beta.1 Grasshopper static contract audit','')]
for name,passed,detail in checks:
    lines.append((('PASS' if passed else 'FAIL')+f' | {name}'+(f' | {detail}' if detail else ''),''))
out='\n'.join(x[0] for x in lines)+'\n'
ART.write_text(out,encoding='utf-8')
print(out,end='')
sys.exit(0 if ok else 1)
