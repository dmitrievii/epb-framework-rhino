#!/usr/bin/env python3
from pathlib import Path
import re, sys
root=Path(__file__).resolve().parents[1]
checks=[]
def c(ok,name):
    checks.append((ok,name)); print(("PASS" if ok else "FAIL")+" | "+name)
ren=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs').read_text(encoding='utf-8')
canon=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs').read_text(encoding='utf-8')
goo=(root/'src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs').read_text(encoding='utf-8')
req=(root/'src/IVANCALC.Eaw.Orchestration/Contracts/EawCalculationRequest.cs').read_text(encoding='utf-8')
mat=(root/'src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs').read_text(encoding='utf-8')
runtime=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs').read_text(encoding='utf-8')
proj=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')

c('class StageDPhotovoltaicComponent' in ren,'canonical Stage-D Photovoltaic component exists')
c('class StageDSolarThermalComponent' in ren,'canonical Stage-D Solar Thermal component exists')
pv=ren[ren.index('class StageDPhotovoltaicComponent'):ren.index('class StageDSolarThermalComponent')]
st=ren[ren.index('class StageDSolarThermalComponent'):]
for token,val in [('MONOCRYSTALLINE_SILICON','0.150'),('MULTICRYSTALLINE_SILICON','0.120'),('AMORPHOUS_SILICON_THIN_FILM','0.040'),('OTHER_THIN_FILM','0.035'),('CIGS_THIN_FILM','0.105'),('CDTE_THIN_FILM','0.095')]:
    c(token in pv and val in pv,f'PV Table-52 mapping {token}={val}')
for token,val in [('UNVENTILATED_BUILDING_ENVELOPE','0.76'),('INTEGRATED','0.76'),('MODERATELY_VENTILATED_LT_0_5M','0.80'),('ROOF_MOUNTED','0.80'),('STRONGLY_VENTILATED','0.82'),('SUCTION_VENTILATED','0.82'),('FREE_STANDING','0.82')]:
    c(token in pv and val in pv,f'PV Table-53 mapping {token}={val}')
c('"PV Surfaces"' in pv and '"PV Area"' in pv,'PV supports geometry or numeric area')
c('"Tilt"' in pv and '"Azimuth"' in pv,'numeric PV route exposes manual orientation')
c('"Peak Power Override"' in pv,'PV exposes optional peak-power override')
c('Numeric-area PV requires finite Tilt' in pv and 'Numeric-area PV requires finite Azimuth' in pv,'numeric area no longer assumes horizontal orientation')
c('Use either PV Surfaces or PV Area, not both' in pv,'PV geometry/area ownership is exclusive')
c('DECLARED_PEAK_POWER_EQ204' in pv and 'H5056_TABLE52_EQ204_DEFAULT' in pv,'PV peak-power provenance distinguishes default vs declared')
c('Legal SolG/Komp/Opt partition is not inferred' in pv,'PV legal partition is not guessed')
for token,eta,a1 in [('SIMPLE','0.80','4.1'),('HIGH_SELECTIVE','0.80','3.5'),('VACUUM_TUBE','0.77','1.9')]:
    c(token in st and eta in st and a1 in st,f'Solar Table-50 mapping {token}')
c('"Collector Type"' in st and '"Served Service"' in st,'Solar Thermal owns product type and served service')
c('"Heating System"' not in st and 'Heating input' not in st.split('RegisterInputParams')[1].split('RegisterOutputParams')[0],'Solar Thermal exposes no Heating input')
c('H5056ExecutionRouteSupported' in goo,'solar typed contract separates authoring from execution support')
c('DeclaredPeakPowerKilowatts' in req,'orchestration PV definition carries declared peak power')
c('pv.DeclaredPeakPowerKilowatts.Value * surface.AreaSquareMetres / pv.TotalAreaSquareMetres' in mat,'declared PV total is conserved across oriented surfaces by active area')
c('EAW-STAGED-ST-430' in runtime,'multi-zone solar allocation is fail-closed')
c('automatic collector-area duplication is prohibited' in runtime,'solar area duplication explicitly prohibited')
c('EAW-STAGED-ST-431' in runtime and 'No Table-49 fixture substitution is permitted' in runtime,'unsupported solar execution is fail-closed without fixture substitution')
for cls in ['EawRenewablePhotovoltaicComponent','EawRenewableSolarThermalComponent']:
    pos=canon.index('class '+cls); chunk=canon[pos:pos+550]
    c('GH_Exposure.hidden' in chunk,f'legacy {cls} hidden compatibility shim')
m=re.search(r'<Version>0\.7\.22-alpha\.(\d+)</Version>',proj); c(bool(m and int(m.group(1))>=6 and 'phase7.22' in proj),'Grasshopper version retains Stage-D D3 renewables in alpha6-or-later cumulative package')
for p in [root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs',root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs',root/'src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs',root/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageD.Tests/Program.cs']:
    text=p.read_text(encoding='utf-8')
    c('<<<<<<<' not in text and '>>>>>>>' not in text and '=======' not in text,f'no merge markers: {p.relative_to(root)}')
passed=sum(ok for ok,_ in checks)
print(f'PHASE 7.22 STAGE D D3 STATIC GATE: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
