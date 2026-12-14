#!/usr/bin/env python3
"""Static regression: GH custom canvas text, EPW adapter parity, Brep roof contract."""
from pathlib import Path

R = Path(__file__).resolve().parents[1]
files = [
    'src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs',
    'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
    'src/IVANCALC.Eaw.Grasshopper/Components/Envelope/EnvelopeAssignmentComponents.cs',
]
for f in files:
    s = (R / f).read_text(encoding='utf-8')
    assert s.count('new Font(') == s.count('GraphicsUnit.Pixel'), f'Unconverted DPI-dependent canvas font in {f}'
    print('PASS', f, s.count('GraphicsUnit.Pixel'), 'pixel-font constructors')

bridge = (R/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/HourlyAtMonthlyBridgeRuntime.cs').read_text(encoding='utf-8')
calc = (R/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/CanonicalH505xCalculateRuntime.cs').read_text(encoding='utf-8')
for family in ('HeatingDhw', 'Rlt', 'Cooling', 'Lighting'):
    assert f'canonicalAdapter.Final{family}Definitions ?? canonicalAdapter.{family}Definitions' in bridge
assert 'model.AuthoringRoute, "HOURLY_EPW"' in calc
assert 'model.HeatingDhwDefinitions.Count != 0' in calc
assert 'Calculate blocked: EPB Model numerical definitions diverged' in calc
print('PASS EPW frozen-final ownership and non-bypassable monthly guard')

roof = (R/'src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs').read_text(encoding='utf-8')
assert 'IEnumerable<Brep> SelectRoofSurfaces' in roof
assert 'SurfaceElementKind.OpaqueRoof' in roof
assert 'da.SetDataList(6, SelectRoofSurfaces(result));' in roof
print('PASS Roof output remains a canonical Rhino Brep list')
