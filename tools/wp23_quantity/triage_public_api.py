#!/usr/bin/env python3
"""Produce an UNREVIEWED, source-backed queue from R0 signatures.
A suffix or string match cannot qualify a physical quantity or unique owner.
"""
import argparse,csv,json,re
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--root',required=True);p.add_argument('--out',required=True);a=p.parse_args()
base=Path(__file__).resolve().parent/'reference'
api=json.loads((base/'WP23_R0_PUBLIC_API.json').read_text())
q=json.loads((Path(a.out)/'WP23_R1_CANONICAL_DICTIONARY.json').read_text())['dictionary']
accepted={(x['source']['file'],x['source_member']) for x in q}
unit_tokens={'Celsius':'°C','WattsPerSquareMetreKelvin':'W/(m² K)','WattsPerMetreKelvin':'W/(m K)','WattsPerSquareMetre':'W/m²','Watts':'W',
 'Wm2':'W/m²','KilowattHours':'kWh','Kwh':'kWh','KWh':'kWh','JoulesPerKilogramKelvin':'J/(kg K)',
 'JoulesPerSquareMetreKelvin':'J/(m² K)','JoulesPerKelvin':'J/K','KilogramsPerCubicMetre':'kg/m³',
 'SquareMetres':'m²','Metres':'m','M3h':'m³/h','KgH':'kg/h','HumidityRatio':'kg/kg','Lux':'lx','Ppm':'ppm','Pascals':'Pa','Kilopascals':'kPa'}
# Only numeric-returning signatures, and only declarations with explicit unit tokens.
words=re.compile(r'(?<![a-z])(?:double|float|decimal|int|long|IReadOnlyList<double>|double\?|IReadOnlyDictionary<string,double>)\b')
rows=[]
for v in api:
 sig=v.get('signature','');kind=v.get('kind','')
 if kind not in ('property','field','parameter','constructor','method'):continue
 if not words.search(sig):continue
 matches=[(token,unit) for token,unit in unit_tokens.items() if token.lower() in sig.lower()]
 if not matches:continue
 token,unit=max(matches,key=lambda x:len(x[0]))
 # Extract only C# identifier words; no role inference.
 if any(v['file']==p and member in sig for p,member in accepted):continue
 rows.append(dict(api_id=v['id'],file=v['file'],line=v['line'],unit_hint=unit,matching_token=token,
  review_status='UNREVIEWED_SYNTAX_CANDIDATE',warning='No verified physical owner, time semantics or unit contract'))
rows.sort(key=lambda x:(x['file'],x['line'],x['api_id']))
out=Path(a.out);out.mkdir(parents=True,exist_ok=True)
with (out/'WP23_R1_UNREVIEWED_API_QUEUE.csv').open('w',encoding='utf-8',newline='') as fh:
 w=csv.DictWriter(fh,fieldnames=list(rows[0]) if rows else ['api_id']);w.writeheader();w.writerows(rows)
print('WP23_R1_UNREVIEWED_QUEUE',len(rows),'out of',len(api),'public/protected declarations')
