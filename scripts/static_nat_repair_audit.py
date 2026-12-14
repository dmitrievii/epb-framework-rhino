#!/usr/bin/env python3
import json,hashlib,sys
from collections import Counter
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
p=ROOT/'normative-data/AT-OIB6-2025/location-climate-index.json'
d=json.loads(p.read_text(encoding='utf-8'))
assert d['schemaVersion']=='1.1.0'
assert d['recordCount']==7847==len(d['records'])
assert len({x['cadastralCommunityNumber'] for x in d['records']})==7847
expected={'B': 328, 'K': 746, 'N': 3040, 'O': 1213, 'S': 381, 'ST': 1593, 'T': 350, 'V': 107, 'W': 89}
actual=dict(Counter(x['federalStateCode'] for x in d['records']))
assert actual==expected,(actual,expected)
s=next(x for x in d['records'] if x['cadastralCommunityNumber']==67612)
assert (s['name'],s['federalStateCode'],s['climateRegionCode'],s['elevationMinimumMetres'],s['elevationMaximumMetres'])==('Schladming','ST','ZA',731,1027)
assert abs(s['normalOutdoorTemperatureAtMinimumElevationCelsius']+13.4)<1e-12
assert abs(s['summerOutdoorTemperatureAtMinimumElevationCelsius']-20.2134)<1e-12
assert d['source']['nat']['worksheets']==['B', 'K', 'N', 'O', 'S', 'ST', 'T', 'V', 'W']
assert d['source']['natT13']['worksheets']==['B', 'K', 'N', 'O', 'S', 'ST', 'T', 'V', 'W']
print('NAT/T13 NATIONWIDE REPAIR AUDIT PASS')
print('records:',d['recordCount'])
print('state counts:',actual)
print('Schladming:',s)
print('dataset sha256:',hashlib.sha256(p.read_bytes()).hexdigest())
