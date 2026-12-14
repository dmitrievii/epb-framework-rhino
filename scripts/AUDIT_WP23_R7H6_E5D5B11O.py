"""Independent arithmetic replay of frozen allocated inputs, no normative admission."""
import sys,json,collections as C,math,pathlib,csv
inp,e,carrier=map(pathlib.Path,sys.argv[1:]); inputs={(x['id'],x['month']):x for x in map(json.loads,inp.open())}; references={(x['climate'],x['service']):x for x in csv.DictReader(carrier.open())};checks=0;worst=0

def check(a,b):
 global checks,worst
 d=abs(a-b);assert math.isfinite(d) and d<1e-7,(a,b,d);checks+=1;worst=max(worst,d)

def pl(x,fc):
 s=x['buffer']/x['rating']
 if x['large']:return .974 if fc<.5 else .974+.05*(fc-.5)
 if s==0:return .588 if fc<.5 else .588+.822*(fc-.5)
 if s<30:return .588+.01*s if fc<.5 else .177+.02*s-.02*fc*(s-41.1)
 return .888 if fc<.5 else .888+.222*(fc-.5)
policies={'Legacy':(False,0,False),'HourlySource':(True,0,False),'MonthlyLinearDailySource':(False,1,False),'DailyLinearDailySource':(False,2,False),'MonthlyLinearHourlySource':(True,1,False),'HourlyLinearHourlySource':(True,3,False),'HourlySourceConservative':(True,0,True),'HourlyLinearConservative':(True,3,True)}
state={}; parent={}; daily={}; receipts=0; rejected=C.Counter(); validcells=0
for k,x in inputs.items():
 parent[k]={(c['daily'],c['hourly']):c for c in x['cells']};assert len(parent[k])==len(x['cells']);d=C.defaultdict(lambda:[0,0]);
 for c in x['cells']:d[c['daily']][0]+=c['heatH'];d[c['daily']][1]+=c['hours']*max(0,x['indoor']-c['hourly'])
 daily[k]=d
for line in (e/'B11O_CELLS.jsonl').open():
 y=json.loads(line);receipts+=1;k=y['id'],y['month'];x=inputs[k];c=parent[k][y['daily'],y['hourly']];p=y['policy'];hour,curve,con=policies[p];q,w=daily[k][c['daily']];h=q*c['hours']*max(0,x['indoor']-c['hourly'])/w if con and q>0 else c['heatH'];h=0 if con and q==0 else h;tw=c['heatW'];source=c['hourly'] if hour else c['daily'];sink=c['sinkH'] if curve==0 else x['indoor']+(x['designFlow']-x['indoor'])*(x['load'] if curve==1 else max(0,(x['limit']-(c['daily'] if curve==2 else c['hourly']))/(x['limit']-x['design'])))
 for a,b in [(h,y['heatH']),(tw,y['heatW']),(source,y['sourceH']),(sink,y['sinkH']),(c['sinkW'],y['sinkW'])]:check(a,b)
 cap=lambda sk,so:x['rating']*(1-.00318*(sk-35)+.0233*(so-7));ch=cap(sink,source) if h else 0;cw=cap(c['sinkW'],c['hourly']) if tw else 0
 a=state.setdefault((*k,p),dict(h=0,w=0,th=0,tw=0,qh=0,qw=0,bad=0,high=0,fc=0,daily=C.defaultdict(float),seen=set())); assert (c['daily'],c['hourly']) not in a['seen'];a['seen'].add((c['daily'],c['hourly']));a['qh']+=h;a['qw']+=tw;a['daily'][c['daily']]+=h
 if h>0 and sink<=source:
  assert y['issue']=='NONPOSITIVE_LIFT_H';a['bad']+=1;rejected[y['issue']]+=1;continue
 assert y['issue']=='OK',y['issue'];validcells+=1;check(ch,y['capH']);check(cw,y['capW']);fh=h/ch if h else 0;fw=tw/cw if tw else 0;mg=max(.5,(fh+fw)/c['hours']) if x['mod'] else 1;rh=fh/mg;rw=fw/mg;fc=(rh+rw)/c['hours'];assert 0<=fc<=1+1e-10;fpl=pl(x,min(1,fc));fmg=1+.2*(1-mg) if x['mod'] else 1
 energy=lambda heat,sk,so:heat*(sk-so)/((273.15+sk)*x['f0']*fpl*fmg) if heat else 0
 eh=energy(h,sink,source);ew=energy(tw,c['sinkW'],c['hourly']);assert eh<=h+1e-10 and ew<=tw+1e-10
 r=y['r'];assert r['valid'];
 for aa,bb in [(mg,r['mgH']),(mg,r['mgW']),(rh,r['runtimeH']),(rw,r['runtimeW']),(eh,r['electricityH']),(ew,r['electricityW']),(rh*mg*ch,h),(rw*mg*cw,tw)]:check(aa,bb)
 if h:check(fc,r['fcH']);check(fpl,r['plH'])
 if tw:check(fc,r['fcW']);check(fpl,r['plW'])
 a['h']+=eh;a['w']+=ew;a['th']+=rh;a['tw']+=rw;a['high']+=int(fc>=.5);a['fc']=max(a['fc'],fc)
rows=[]; annual=C.defaultdict(list)
for y in map(json.loads,(e/'B11O_MONTHLY.jsonl').open()):
 k=y['id'],y['month'];x=inputs[k];a=state.pop((*k,y['policy']));assert y['valid']==(a['bad']==0);assert y['bad']==a['bad'];check(a['qh'],y['heatH']);check(a['qw'],y['heatW']);
 for j,(q,w) in daily[k].items():check(a['daily'][j],q)
 boiler=x['requiredH']-a['qh'];br=max(0,boiler)/x['rating'];check(boiler,y['boilerHeat']);check(br,y['boilerRuntime']);
 rated=x['pumpW']*2.5*x['usefulW']/x['rating'];check(rated,y['ratedStoreW']);check(x['pumpW']*2.5*x['usefulW']/x['chargingRating'],x['oldStoreW'])
 if y['valid']:
  nc=x['pumpH']*(a['th']+br);ns=x['pumpW']*a['th'] if x['buffer']>0 else 0;aux=x['aux']-x['oldCirc']-x['oldStoreH']+nc+ns
  for aa,bb in [(a['h'],y['electricityH']),(a['w'],y['electricityW']),(a['th'],y['runtimeH']),(a['tw'],y['runtimeW']),(nc,y['newCirc']),(ns,y['newStoreH']),(aux,y['newAux']),(aux-x['oldStoreW']+rated,y['newAuxRated']),(x['oldAuxH']-x['oldCirc']-x['oldStoreH']+nc+ns,y['newAuxH']),(.5*(nc+ns-x['oldCirc']-x['oldStoreH']),y['recoveryDelta']),(a['fc'],y['maxFc'])]:check(aa,bb)
  if x['priorHeb'] is not None:
   for aa,bb in [(a['h']+a['w']+x['aux'],y['hebFrozen']),(a['h']+a['w']+aux,y['hebCoupled']),(a['h']+a['w']+aux-x['oldStoreW']+rated,y['hebRated'])]:check(aa,bb)
 else:assert y['electricityH'] is None and y['electricityW'] is None
 rows.append(y);annual[y['id'],y['policy']].append(y)
assert not state
out=[]
for (i,p),rr in annual.items():
 assert len(rr)==12;ok=all(r['valid'] for r in rr);r=dict(id=i,policy=p,valid=ok,invalidMonths=sum(not r['valid'] for r in rr));
 for key in ['electricityH','electricityW','runtimeH','runtimeW','heatH','heatW','oldAux','newAux','newAuxH','newAuxRated','newStoreW','ratedStoreW','recoveryDelta','hebFrozen','hebCoupled','hebRated','high']:
  r[key]=sum(x[key] for x in rr) if ok and all(x[key] is not None for x in rr) else None
 if i.startswith('T48'):
  cl='reference' if '-RK-' in i else 'site'
  for key,service in [('electricityH','Heating'),('electricityW','DHW'),('newAuxH','Heating_aux'),('ratedStoreW','DHW_aux')]:
   z=references[cl,service];r[key+'Match']=ok and float(z['electricity_min'])<=r[key]<=float(z['electricity_max'])
 else:
  for key in ['hebFrozen','hebCoupled','hebRated']:r[key+'Specific']=r[key]/192 if r[key] is not None else None
 out.append(r)
def write(name,items):
 fields=list(dict.fromkeys(k for r in items for k in r));f=(e/name).open('w',newline='');w=csv.DictWriter(f,fields);w.writeheader();w.writerows(items);f.close()
write('B11O_ANNUAL.csv',out);write('B11O_MONTHLY.csv',rows)
summary=dict(inputMonths=len(inputs),monthly=len(rows),annual=len(out),admissibleAnnual=sum(r['valid'] for r in out),admissibleMonths=sum(r['valid'] for r in rows),cellReceipts=receipts,validCells=validcells,rejectedCells=dict(rejected),independentChecks=checks,maxError=worst,carrierMatches={k:sum(r.get(k,False) for r in out) for k in ['electricityHMatch','electricityWMatch','newAuxHMatch','ratedStoreWMatch']},admission='HOLD')
(e/'B11O_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary))
