#!/usr/bin/env python3
"""Targeted adaptive thermal qualification; optional actual compiled benchmark execution.
Annual 24-zone fixture is thermal-only, not a native integrated plant run.
"""
import argparse, json, pathlib, math, collections, subprocess
p=argparse.ArgumentParser();p.add_argument('--bench',type=pathlib.Path);p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--dotnet',default='dotnet');a=p.parse_args();E=a.output.resolve();E.mkdir(parents=True,exist_ok=True)
if a.bench:
 for z,h,g,flags in [(4,168,'chain',[]),(24,168,'grid',['changing','hot']),(48,48,'grid',['changing']),(64,48,'pairs',[]),(128,24,'chain',[]),(200,24,'grid',[]),(256,24,'chain',[]),(24,9504,'grid',['changing','hot'])]:
  long=h==9504;name='annual24' if long else f'{g}_{z}'
  modes=['natural','stable-Auto'] if long else ['natural','condensed','stable-Auto','stable-NaturalSparse','stable-Condensed']+(['stable-Dense'] if z==4 else [])
  for mode in modes:
   with (E/(name+'_'+mode+'.json')).open('w') as f:subprocess.run([a.dotnet,str(a.bench.resolve()),str(z),str(h),'1' if long else '3',g,mode,*flags,'export',str(E/(name+'_'+mode+'.result.json'))],stdout=f,check=True)
 with (E/'probe.json').open('w') as f:subprocess.run([a.dotnet,str(a.bench.resolve()),'probe'],stdout=f,check=True)
fixtures=['chain_4','grid_24','grid_48','pairs_64','chain_128','grid_200','chain_256','annual24']
records=[]
def compare(x,y,*,exact=False):
 d=collections.defaultdict(float); counts=collections.Counter()
 def walk(x,y,key=''):
  if isinstance(x,dict):
   assert isinstance(y,dict) and x.keys()==y.keys(),key
   for k in x:walk(x[k],y[k],k if key=='Hours' or not key else key)
  elif isinstance(x,list):
   assert len(x)==len(y),key
   for a,b in zip(x,y):walk(a,b,key)
  elif isinstance(x,(int,float)) and not isinstance(x,bool):
   assert math.isfinite(x) and math.isfinite(y),(key,x,y);delta=abs(x-y);d[key]=max(d[key],delta);counts[key]+=1
   if 'Residual' in key: assert abs(x)<=1e-3 and abs(y)<=1e-3,(key,x,y)
   elif exact:assert delta==0,(key,delta)
   elif 'Temperature' in key or 'SetpointKelvin' in key:assert delta<=1e-8,(key,delta)
   elif 'Watts' in key:assert delta<=1e-6,(key,delta)
   elif key in ['PhysicalStoredEnergyJoules','ExternalAndGeneratedEnergyJoules']:assert delta<=1e-3,(key,delta)
   else:assert delta==0,(key,delta)
  else: assert x==y,(key,x,y)
 walk(x,y)
 return dict(numericValuesCompared=sum(counts.values()),maximumAbsoluteDifferenceByField=dict(d))
for name in fixtures:
 p=E/(name+'_natural.json');q=E/(name+'_stable-Auto.json')
 if not p.exists() or not q.exists() or not q.stat().st_size:continue
 b,c=json.loads(p.read_text()),json.loads(q.read_text());assert b['Status']==c['Status']=='PASS'
 print(name, b['MedianSeconds'],c['MedianSeconds'], c['Phases'],flush=True)
 x=json.loads((E/(name+'_natural.result.json')).read_text());y=json.loads((E/(name+'_stable-Auto.result.json')).read_text());selected=next(k.removeprefix('matrix_strategy_') for k in c['Phases'] if k.startswith('matrix_strategy_'))
 delta=compare(x,y,exact=selected!='Condensed');modes={}
 if name!='annual24':
  for m in ['stable-NaturalSparse','stable-Condensed','stable-Dense','condensed']:
   p=E/(name+'_'+m+'.json');q=E/(name+'_'+m+'.result.json')
   if not p.exists() or not q.exists() or not p.stat().st_size:continue
   j=json.loads(p.read_text());assert j['Status']=='PASS';z=json.loads(q.read_text());r=compare(x,z,exact=m in ('stable-NaturalSparse','stable-Dense'));modes[m]={'metrics':j,**r}
  if 'stable-Condensed' in modes and 'condensed' in modes:assert modes['stable-Condensed']['metrics']['ResultSha256']==modes['condensed']['metrics']['ResultSha256'],name
  if 'stable-'+selected in modes:assert modes['stable-'+selected]['metrics']['ResultSha256']==c['ResultSha256'],name
 records.append(dict(case=name,baseline=b,candidate=c,selected=selected,speedup=b['MedianSeconds']/c['MedianSeconds'],**delta,modes=modes))
(E/'comparison.json').write_text(json.dumps(records,indent=2)+'\n')
assert len(records)==8, "incomplete matrix qualification"
assert json.loads((E/'probe.json').read_text())['Status']=='PASS'
print('matrix comparisons',len(records),sum(r['numericValuesCompared'] for r in records))
