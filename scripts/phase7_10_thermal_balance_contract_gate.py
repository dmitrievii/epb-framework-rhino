#!/usr/bin/env python3
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
issues=[]
def req(ok,msg):
    if not ok: issues.append(msg)
def text(rel):
    p=ROOT/rel
    req(p.is_file(), f"missing:{rel}")
    return p.read_text(encoding='utf-8') if p.is_file() else ''
contract=text('src/EPB/Core/IVANCALC.Epb.Core/Building/EpbThermalBalanceContracts.cs')
facade=text('src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016ThermalBalanceFacade.cs')
bridge=text('src/IVANCALC.Eaw.Orchestration/National/AT/At2025ThermalBalanceBridge.cs')
gh=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EpbThermalBalanceComponent.cs')
results=text('src/IVANCALC.Eaw.Grasshopper/Components/Results/ThermalBalanceResultsComponent.cs')
req('EpbThermalBalanceResult' in contract,'contract-root')
req('CoolingIntermittencyReductionFactor' in contract,'iso-cooling-factor')
req('NationalCoolingCorrectionFactor' in contract,'national-cooling-factor')
req('Iso52016Monthly.CalculateFromPreprocessedTerms' in facade,'shared-monthly-route')
req('Iso52016HourlySolver.Calculate' in facade,'hourly-route')
req('At2025ThermalBalanceBridge' in bridge,'at2025-bridge')
req('26084D6E-9BF8-521E-A740-6333A8A05EB7' in gh,'gh-balance-guid')
req('Phase44ComponentRuntime.ExecuteComplete(model)' in gh,'gh-at2025-execute-complete-route')
req('AT2025 Hourly' in gh and 'legacy ISO13790 5R1C' in gh,'gh-at2025-hourly-and-legacy-fail-closed')
req('E9831715-35BD-593B-8D96-46794653988E' in results.upper(),'gh-results-guid')
all_cs='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (ROOT/'src/IVANCALC.Eaw.Grasshopper').rglob('*.cs'))
req('class Iso52016MonthlyComponent' not in all_cs,'duplicate-monthly-component')
if issues:
    print(f"FAIL phase7.10 thermal-balance contract gate: {len(issues)} issue(s)")
    for x in issues: print(' -',x)
    raise SystemExit(1)
print('PASS phase7.10 unified thermal-balance contract gate')
