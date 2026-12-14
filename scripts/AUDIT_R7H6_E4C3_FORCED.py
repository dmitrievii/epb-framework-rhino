#!/usr/bin/env python3
"""Qualification-only native condensed vs ordinary adaptive dense export.
Exact structure/categorical values; diagnostic numerical tolerances only.
"""
import argparse,collections,csv,hashlib,io,itertools,json,math,pathlib,re,zipfile
p=argparse.ArgumentParser();p.add_argument('--output',type=pathlib.Path,required=True);a=p.parse_args();E=a.output
case='e2b-envelope';b=E/'annual_native'/(case+'.physical.zip');c=E/'annual_forced'/(case+'.physical.zip')
counts=collections.Counter();maxima=collections.defaultdict(float);fingerprints=collections.Counter();same=[];changed=[];rows={}
def compare(x,y,path=()):
 key=path[-1].lower() if path else '';group='/'.join(path)
 if isinstance(x,dict):
  assert isinstance(y,dict) and x.keys()==y.keys(),(group,'keys')
  for k in x:compare(x[k],y[k],path+(k,))
 elif isinstance(x,list):
  assert isinstance(y,list) and len(x)==len(y),(group,'length',len(x),len(y))
  for j,k in zip(x,y):compare(j,k,path)
 elif isinstance(x,(int,float)) and not isinstance(x,bool):
  assert isinstance(y,(int,float)) and not isinstance(y,bool) and math.isfinite(x) and math.isfinite(y),(group,x,y)
  delta=abs(x-y);counts[group]+=1;maxima[group]=max(maxima[group],delta)
  allkeys='/'.join(path).lower()
  if 'residual' in allkeys:
   limit=1e-7 if 'kwh' in allkeys else 1e-3
   assert abs(x)<=limit and abs(y)<=limit,(group,x,y)
  elif 'joules' in allkeys:assert delta<=1e-3,(group,delta)
  elif 'watts' in allkeys:assert delta<=1e-6,(group,delta)
  elif 'kwh' in allkeys:assert delta<=1e-7,(group,delta)
  elif isinstance(x,int) and isinstance(y,int):assert x==y,(group,x,y)
  else:assert delta<=1e-8,(group,delta)
 elif x!=y:
  assert key in ('fingerprint','acceptedevidencefingerprint') and isinstance(x,str) and isinstance(y,str) and re.fullmatch('[0-9a-f]{64}',x) and re.fullmatch('[0-9a-f]{64}',y),(group,x,y)
  fingerprints[group]+=1
with zipfile.ZipFile(b) as x,zipfile.ZipFile(c) as y:
 assert x.namelist()==y.namelist() and x.testzip() is None and y.testzip() is None
 for n in x.namelist():
  if x.read(n)==y.read(n):same.append(n);continue
  changed.append(n)
  if n.endswith('.jsonl'):
   count=0
   with x.open(n) as xx,y.open(n) as yy:
    for l,r in itertools.zip_longest(xx,yy):
     assert l is not None and r is not None,(n,'row count');compare(json.loads(l),json.loads(r),(n,));count+=1
   rows[n]=count
  elif n.endswith('.json'):compare(json.loads(x.read(n)),json.loads(y.read(n)),(n,))
  elif n.endswith('.csv'):
   with x.open(n) as xx,y.open(n) as yy:
    rx=csv.DictReader(io.TextIOWrapper(xx));ry=csv.DictReader(io.TextIOWrapper(yy));assert rx.fieldnames==ry.fieldnames;count=0
    for l,r in itertools.zip_longest(rx,ry):
     assert l is not None and r is not None,(n,'row count');count+=1
     for k in l:
      if l[k]==r[k]:continue
      assert 'kwh' in k.lower(),(n,k,l[k],r[k]);compare(float(l[k]),float(r[k]),(n,k))
    rows[n]=count
  else:raise AssertionError(n)
base=json.loads((E/'annual_native'/(case+'.json')).read_text());candidate=json.loads((E/'annual_forced'/(case+'.json')).read_text());assert base['Status']==candidate['Status']=='PASS' and candidate['AcceptedHours']==9504
phases={v['Name']:v['Calls'] for v in json.loads((E/'annual_forced'/(case+'.profile.json')).read_text())};assert phases['matrix_strategy_Condensed']==1 and not phases.get('matrix_strategy_fallback_natural') and phases['matrix_symbolic_build']==1
result=dict(status='PASS',case=case,acceptedHours=candidate['AcceptedHours'],baseCarrierKwh=base['Carrier'],condensedCarrierKwh=candidate['Carrier'],baseMaxResidualJ=base['MaximumThermalResidualJoules'],condensedMaxResidualJ=candidate['MaximumThermalResidualJoules'],numericValuesCompared=sum(counts.values()),identicalDatasets=same,changedDatasets=changed,comparedRows=rows,fingerprintDifferences=dict(fingerprints),maxDifferenceTemperatureK=max((v for k,v in maxima.items() if 'temperature' in k.lower() or 'celsius' in k.lower()),default=0),maxDifferencePowerW=max((v for k,v in maxima.items() if 'watts' in k.lower()),default=0),maxDifferenceKwh=max((v for k,v in maxima.items() if 'kwh' in k.lower()),default=0),symbolicBuilds=phases['matrix_symbolic_build'],symbolicReuses=phases.get('matrix_symbolic_reuse',0),fullFieldMaxima={k:v for k,v in maxima.items() if v!=0})
(E/'forced_comparison.json').write_text(json.dumps(result,indent=2)+'\n');print({k:v for k,v in result.items() if k!='fullFieldMaxima'})
