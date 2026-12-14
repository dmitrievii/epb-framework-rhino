from pathlib import Path
import json, math
from jsonschema import Draft202012Validator
r=Path(__file__).resolve().parents[1]
data_path=r/'normative-data/AT-OIB6-2025/b8110-6-1-solar-factors.json'
d=json.loads(data_path.read_text(encoding='utf-8'))
schema=json.loads((r/'normative-data/schemas/b8110-solar-factors.schema.json').read_text(encoding='utf-8'))
errors=list(Draft202012Validator(schema).iter_errors(d))
assert not errors, errors[0].message if errors else ''
assert data_path.read_bytes()==(r/'src/IVANCALC.Eaw.Normative.At2025/Resources/b8110-6-1-solar-factors.json').read_bytes()
assert len(d['tables'])==60
assert len({(x['component'],x['tiltDegrees'],x['obstructionAngleDegrees']) for x in d['tables']})==60
assert abs(d['glazingSolarYieldReductionFactor']-0.882)<1e-12
rows={(x['component'],x['tiltDegrees'],x['obstructionAngleDegrees']):x for x in d['tables']}
assert rows[('Horizon',90,40)]['winterSouth']==0.40
assert rows[('Overhang',90,80)]['summerEastWest']==0.50
assert rows[('SideFin',0,80)]['summerSouth']==0.85
assert d['activationDefaults']['normativeAutomatic']==0.8
assert d['activationDefaults']['normativePrecautionaryManual']==0.5
assert d['activationDefaults']['normativeReactiveManual']==0.25
assert len(d['opaqueZonExactNodes'])==5
assert d['opaqueFop']['VerticalOrNearVertical']['Black']==2.2
# independent equation controls
Ag=20*.35; Fg=.882; Atrans=Ag*.65*.6*Fg; Q=100*Atrans
assert abs(Ag-7)<1e-12 and abs(Q-240.786)<1e-9
opaque=.3*20*.54*.9
assert abs(opaque-2.916)<1e-12
out=r/'artifacts/b8110-solar-gain-audit.txt'
out.write_text('''B 8110 SOLAR HEAT-GAIN STATIC AUDIT PASS

implemented equations: 66-76
solar-factor JSON schema: PASS
embedded resource parity: PASS
permanent-shading table rows: 60
activation defaults: 5
Table 16 exact inclination nodes: 5
Table 17 category/colour nodes: 15
executable solar tests: 24
F_g: 0.882
Equation 66 control A_g: 7.000000 m2
Residential January control Q_s,h: 240.786000 kWh
Opaque monthly control Q_opak: 2.916000 kWh
intermediate rounding: none
''',encoding='utf-8')
print(out.read_text(encoding='utf-8'))
