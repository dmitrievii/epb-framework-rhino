#!/usr/bin/env python3
"""Targeted experimental E4C2 qualification. Run both modes against candidate
compiled assembly; natural route remains E4C. No native production promotion.
"""
import argparse, collections, json, pathlib, subprocess, math
p=argparse.ArgumentParser();p.add_argument('--bench',type=pathlib.Path);p.add_argument('--output',type=pathlib.Path,required=True);p.add_argument('--dotnet',default='dotnet');a=p.parse_args();out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
fixtures=[(4,168,'chain',[]),(24,168,'grid',['changing','hot']),(48,48,'grid',['changing']),(64,48,'pairs',[]),(128,24,'chain',[]),(200,24,'grid',[]),(256,24,'chain',[])]
if a.bench:
 for z,h,g,flags in fixtures:
  for mode in ['natural','condensed']:
   name=f'{g}_{z}_{mode}'
   with (out/(name+'.json')).open('w') as f:subprocess.run([a.dotnet,str(a.bench.resolve()),str(z),str(h),'3',g,mode,*flags,'export',str(out/(name+'.result.json'))],stdout=f,check=True)
 with (out/'probe.json').open('w') as f:subprocess.run([a.dotnet,str(a.bench.resolve()),'probe'],stdout=f,check=True)
results=[]
for z,h,g,flags in fixtures:
 n=f'{g}_{z}';b,c=[json.loads((out/(n+'_'+m+'.json')).read_text()) for m in ['natural','condensed']]
 assert b['Status']==c['Status']=='PASS' and b['Residual']<=1e-3 and c['Residual']<=1e-3
 assert all(b[k]==c[k] for k in ['Zones','Nodes','Hours','Edges','Changing','Hot'])
 x,y=[json.loads((out/(n+'_'+m+'.result.json')).read_text()) for m in ['natural','condensed']];d=collections.defaultdict(float);counts=collections.Counter()
 def walk(x,y,key=''):
  if isinstance(x,dict):
   assert x.keys()==y.keys()
   for k in x:walk(x[k],y[k],k if key=='Hours' or not key else key)
  elif isinstance(x,list):
   assert len(x)==len(y)
   for xx,yy in zip(x,y):walk(xx,yy,key)
  elif isinstance(x,(int,float)):
   assert math.isfinite(x) and math.isfinite(y);delta=abs(x-y);d[key]=max(d[key],delta);counts[key]+=1
   if 'Residual' in key: assert abs(x)<=1e-3 and abs(y)<=1e-3
   elif 'Temperature' in key or 'SetpointKelvin' in key:assert delta<=1e-8,(n,key,delta)
   elif 'Watts' in key:assert delta<=1e-6,(n,key,delta)
   elif key in ['PhysicalStoredEnergyJoules','ExternalAndGeneratedEnergyJoules']:assert delta<=1e-3,(n,key,delta)
   else:assert delta==0,(n,key,delta)
  else:assert x==y
 walk(x,y)
 results.append(dict(case=n,baseline=b,candidate=c,maximumAbsoluteDifferenceByField=dict(d),numericValuesCompared=sum(counts.values()),speedup=b['MedianSeconds']/c['MedianSeconds']))
assert json.loads((out/'probe.json').read_text())['Status']=='PASS'
(out/'comparison.json').write_text(json.dumps(results,indent=2)+'\n');print('E4C2 paired numerical checks PASS:',len(results))
