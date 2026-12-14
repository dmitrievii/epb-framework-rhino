from pathlib import Path
r=Path(__file__).resolve().parents[1]
checks=[]
def C(x,n):
    if not x: raise SystemExit('FAIL '+n)
    checks.append(n)
def T(rel): return (r/rel).read_text(encoding='utf-8')
proj=T('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
ui=T('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/UiNormalization.cs')
C('0.7.22-alpha.' in proj,'F1 cumulative release marker')
for marker in ['SystemsPanel = "04 Systems"','AdaptivePanel = "04 Adaptive"','ResultsPanel = "07 Results"','AuditPanel = "08 Audit"','NormalizeContractSubcategory','NormalizeContractExposure','GroundInputVisible','ActiveFacadeInputVisible','AdaptiveStrategyInputVisible','DynamicPeriodInputVisible']:
    C(marker in ui,'ui policy '+marker)

adaptive_groups={
 'AdaptiveProductComponent.cs':('Adaptive Product','primary'),
 'AdaptiveControlStrategyComponent.cs':('Adaptive Settings','primary'),
 'AdaptiveControlComponent.cs':('Adaptive Control','primary'),
 'AdaptiveProductStatesComponent.cs':('Adaptive State Catalog Override','secondary'),
 'AdaptiveEnvelopeStatesComponent.cs':('Adaptive State Override','secondary'),
 'DetailedAdaptiveEnvelopeStateComponent.cs':('Detailed State Override','secondary'),
 'AdaptiveControlSettingsComponent.cs':('Adaptive Settings Override','tertiary'),
 'AdaptiveEnvelopeControlComponent.cs':('Explicit Adaptive Control','tertiary'),
 'AdaptiveEnvelopeAutoControlComponent.cs':('Explicit Auto Control','tertiary'),
 'ActiveFacadeComponent.cs':('Active Facade','quarternary'),
 'ActiveFacadeControlComponent.cs':('Active Facade Control','quarternary'),
 'AdaptiveControlSignalsComponent.cs':('Adaptive Signals — Validation','septenary'),
 'ActivelyVentilatedFacadeStateComponent.cs':('AVF State — Validation','septenary'),
 'ActivelyVentilatedFacadeControlComponent.cs':('AVF Control — Validation','septenary'),
}
for f,(name,exposure) in adaptive_groups.items():
    s=T('src/IVANCALC.Eaw.Grasshopper/Components/'+f)
    C(name in s and 'StageFUiNormalization.AdaptivePanel' in s and f'GH_Exposure.{exposure}' in s,'Adaptive consolidated palette '+f)

systems=T('src/IVANCALC.Eaw.Grasshopper/Components/Systems/AdvancedTechnicalSystemComponents.cs')
C('StageFUiNormalization.SystemsPanel' in systems and '"04 Systems Advanced"' not in systems,'custom systems consolidated to 04 Systems')
for marker in ['eaw.system.advanced.boiler" => GH_Exposure.tertiary','eaw.system.advanced.rlt-unit" => GH_Exposure.quarternary','eaw.system.advanced.cooling-distribution" => GH_Exposure.septenary']:
    C(marker in ui,'Systems exposure band '+marker)

energy=T('src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs');C('StageFUiNormalization.ResultsPanel' in energy and '"06 Results"' not in energy,'Energy Charts normalized to 07 Results')
groundAudit=T('src/IVANCALC.Eaw.Grasshopper/Components/Building/ClimateAndBuildingContextComponents.cs');C('Ground Audit' in groundAudit and 'StageFUiNormalization.AuditPanel' in groundAudit and 'GH_Exposure.secondary' in groundAudit,'Ground Audit inspection surface')

ground=T('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/GroundModelComponent.cs')
for bad in ['ISO 13370 Annex-B default: sand/gravel','λg=1.5; ρc=3.0e6','Horizontal — Annex D','Vertical — Annex D']:
    C(bad not in ground,'ground list source text removed '+bad)
C('ApplyGroundVisibility(this, "SLAB_ON_GROUND", "UNKNOWN", "NONE")' in ground and 'ApplyGroundVisibility(this, typeText, soilText, edgeText)' in ground,'ground conditional inputs wired')

dyn=T('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/DynamicConstructionComponent.cs')
for bad in ['daily weather/setback','short control variation','e.g. ground-period property']: C(bad not in dyn,'dynamic period label shortened '+bad)
C('ApplyDynamicPeriodVisibility' in dyn,'dynamic custom period conditional')

opaque=T('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalAuthoringComponents.cs')
for bad in ['Very light — 50 kJ/(m²K)','Very heavy — 250 kJ/(m²K)']: C(bad not in opaque,'C-class list shortened '+bad)
C('ScheduleValueList(d,this,5,"Surface Colour"' in opaque and all(v in opaque for v in [r'\"LIGHT\"',r'\"INTERMEDIATE\"',r'\"DARK\"']),'surface colour auto value list')
C('Ug={x.GlazingThermalTransmittanceUgWattsPerSquareMetreKelvin' in opaque and 'g={x.SolarEnergyTransmittance' in opaque and 'Tv={x.VisibleTransmittance' in opaque,'window selector retains Ug/g/Tv')

strategy=T('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveControlStrategyComponent.cs')
C('Integrated (unsupported)' in strategy and 'no ISO reference algorithm' not in strategy,'control list shortened')
C('ScheduleBooleanToggle(document,this,3,"Heating Available",true)' in strategy and 'ScheduleBooleanToggle(document,this,5,"Occupant Correction",true)' in strategy,'adaptive boolean controls attached')
C('ApplyAdaptiveStrategyVisibility' in strategy,'adaptive conditional inputs wired')
product=T('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveProductComponent.cs');C('External roller / chromogenic' in product and 'External/integrated roller' not in product,'adaptive product list shortened')
avf=T('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/ActiveFacadeComponent.cs');C('Hybrid (unsupported)' in avf and 'ApplyActiveFacadeVisibility' in avf,'AVF short label + conditional inputs')
avfc=T('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/ActiveFacadeControlComponent.cs')
for marker in ['EawValueListItemSpec("None"','EawValueListItemSpec("Supply"','EawValueListItemSpec("Extract"','EawValueListItemSpec("Supply + extract"','AM1 · 24 h needs + operative T']:
    C(marker in avfc,'AVF control short label '+marker)
C('Real · Site' in energy and 'Reference · Reference' in energy,'chart scenario labels shortened')

allcs='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (r/'src/IVANCALC.Eaw.Grasshopper').rglob('*.cs'))
C('<<<<<<<' not in allcs and '>>>>>>>' not in allcs,'no merge markers')
print(f'STAGE F F1 UI STATIC GATE PASS: {len(checks)}/{len(checks)}')
