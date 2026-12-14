from pathlib import Path
import sys
root=Path(__file__).resolve().parents[1]
checks=[]
def C(ok,name):
    checks.append((bool(ok),name))

def text(rel): return (root/rel).read_text(encoding='utf-8')
csproj=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
policy=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Reporting/ReportHarmonization.cs')
goo=text('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs')
infra=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
audit=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Reporting/AuditEvidenceComponentRuntime.cs')
base=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawContractRuntime.cs')
calc=text('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs')
stagec=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs')
C('<Version>0.7.22-alpha.' in csproj,'alpha13-or-later cumulative release')
C('phase7.22-' in csproj,'F2 cumulative Phase 7.22 release marker')
for token in ['ReportSchemaVersion = "2.0"','StatusUnresolved','StatusUnsupported','StatusDeprecated','OriginDefault','OriginOverride','OriginDerived','ResolutionUnresolved','Collect(EawModel model)','Collect(EawCalculationResultData result)','FromSourceReference','DiagnosticsSummaryObject','DeprecationMessage','CanonicalReplacement']:
    C(token in policy,'policy '+token)
for token in ['string Status { get; init; }','string? ResolutionHint { get; init; }','string? NormativeReference { get; init; }','record EawProvenanceEntry','IReadOnlyList<EawProvenanceEntry> Provenance','ReportSchemaVersion { get; init; } = "2.0"']:
    C(token in goo,'contract '+token)
C('NormativeReference = d.NormReference is null ? null' in infra,'core norm reference retained')
C('NormalizeDiagnostics(entries)' in infra,'factory normalizes diagnostics')
C('DiagnosticSummary(materialized)' in infra,'factory semantic summary')
C('Provenance = provenanceRows' in infra,'factory provenance payload')
for fn in ['diagnostics-summary.json','provenance.json','provenance.csv']:
    C(fn in audit,'evidence '+fn)
C('WriteProvenance' in audit,'provenance CSV writer')
C('reportSchemaVersion = StageFReportHarmonization.ReportSchemaVersion' in audit,'manifest schema')
C('EawDiagnosticsFactory.Build("EAW Source Closure", diagnostics, provenance)' in audit,'source closure carries provenance')
C('StatusUnresolved or StageFReportHarmonization.StatusUnsupported' in audit,'source closure semantic blockers')
C('StageFReportHarmonization.Collect(model)' in calc,'calculation result model provenance')
C('StageFReportHarmonization.Collect(host)' in calc,'mixed result provenance')
C('StageFReportHarmonization.Collect(model)' in stagec,'Stage-C result provenance')
C('Exposure == GH_Exposure.hidden' in base and 'DeprecationMessage' in base,'hidden canonical deprecation')
for rel,name,canonical in [
 ('src/IVANCALC.Eaw.Grasshopper/Components/Building/WeatherDataComponent.cs','Weather Data','Climate'),
 ('src/IVANCALC.Eaw.Grasshopper/Components/Building/ExternalClimateComponent.cs','External Climate','Climate Reader'),
 ('src/IVANCALC.Eaw.Grasshopper/Components/Building/OccupancyProfileComponent.cs','Occupancy Profile','Indoor Conditions'),
 ('src/IVANCALC.Eaw.Grasshopper/Components/Systems/HourlySystemContextComponent.cs','Hourly System Context','Systems'),
 ('src/IVANCALC.Eaw.Grasshopper/Components/Building/ResolvedEpbModelComponent.cs','Resolved EPB Model','EPB Model'),
 ('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EpbThermalBalanceComponent.cs','Thermal Balance','Calculate')]:
    t=text(rel); C('GH_Exposure.hidden' in t and 'DeprecationMessage' in t and canonical in t,'direct deprecation '+name)
# Validation/demo routes remain explicit compatibility/advanced, never production selector literals in the F2 report policy.
C('DEMO_XLS' not in policy and 'Part2Compatibility' not in policy,'report layer does not invent validation selectors')
failed=[n for ok,n in checks if not ok]
if failed:
    print(f'STAGE F F2 STATIC GATE FAILED: {len(failed)}/{len(checks)}')
    for n in failed: print('FAIL',n)
    sys.exit(1)
print(f'STAGE F F2 STATIC GATE PASS: {len(checks)}/{len(checks)}')
