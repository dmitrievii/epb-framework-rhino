#!/usr/bin/env python3
"""Independent arithmetic replay of compiled allocated-heat receipts; no reference used in forward model."""
import collections, csv, json, math, pathlib, sys
E=pathlib.Path(sys.argv[1]); refs=pathlib.Path(sys.argv[2]);
def load(n):return [json.loads(l) for l in (E/n).open()]
inputs=load('B11N_INPUTS.jsonl'); groups=load('B11N_GROUPS.jsonl'); months=load('B11N_MONTHLY.jsonl')
by={(x['id'],x['month'],x['policy'],x['receipt']['index']):x['receipt'] for x in groups}; assert len(by)==len(groups)
mb={(x['id'],x['month'],x['policy']):x for x in months};assert len(mb)==len(months)
checks=0;err=0

def eq(a,b):
 global checks,err
 if a is None or b is None or isinstance(a,(str,bool)) or isinstance(b,(str,bool)):assert a==b,(a,b)
 else:
  d=abs(a-b);assert math.isfinite(d) and d<1e-8,(a,b,d);err=max(err,d)
 checks+=1

def factor(large,buff,rating,fc):
 s=buff/rating
 if large:return .974+max(0,fc-.5)*.05
 if s==0:return .588+max(0,fc-.5)*.822
 if s>=30:return .888+max(0,fc-.5)*.222
 return .588+.01*s if fc<.5 else .177+.02*s-.02*fc*(s-41.1)

policies=['JointCalendar','HourlyCalendar','DailyCalendar','HourlySeparateModulation','SourceIndexHourly','SourceIndexSplit']
for m in inputs:
 c=m['cells']; hmargin=collections.defaultdict(float); wmargin=collections.defaultdict(float)
 for x in c:
  if m['days']>0:hmargin[x['daily']]+=x['hours']
  wmargin[x['hourly']]+=x['hours']
  for svc,cls in [('H','daily'),('W','hourly')]:
   if x['heat'+svc]>0:
    capacity=m['rating']*(1-.00318*(x['sink'+svc]-35)+.0233*(x[cls]-7))
    eq(x['capacity'+svc],capacity)
 for policy in policies:
  index=policy.startswith('SourceIndex'); separate=policy in ('SourceIndexSplit','HourlySeparateModulation'); parts=collections.defaultdict(list)
  for x in c:
   if index:
    parts[str(x['daily'])].append(dict(x,heatW=0));parts[str(x['hourly'])].append(dict(x,heatH=0))
   else:
    k=f"{x['daily']}:{x['hourly']}" if policy=='JointCalendar' else str(x['daily'] if policy=='DailyCalendar' else x['hourly']);parts[k].append(x)
  rs=[]; covered=[0.,0.]
  for k,cc in parts.items():
   hh=sum(x['heatH'] for x in cc);ww=sum(x['heatW'] for x in cc);covered[0]+=hh;covered[1]+=ww
   fh=sum(x['heatH']/x['capacityH'] for x in cc if x['heatH']>0);fw=sum(x['heatW']/x['capacityW'] for x in cc if x['heatW']>0)
   if fh+fw==0:continue
   n=wmargin[int(k)] if index else sum(x['hours'] for x in cc);nd=hmargin[int(k)] if policy=='SourceIndexSplit' else n
   rh=(fh if separate else fh+fw)/n if n else 0;rw=(fw if separate else fh+fw)/n if n else 0
   mh=max(.5,rh) if m['mod'] else 1;mw=max(.5,rw) if m['mod'] else 1
   th=fh/mh;tw=fw/mw;t=th+tw;fch=t/nd if fh>0 and nd>0 else None;fcw=t/n if fw>0 and n>0 else None
   reason='NO_HOURLY_MARGIN' if n<=0 else 'MODULATION_ABOVE_ONE' if max(mh,mw)>1+1e-10 else 'COMBINED_RUNTIME_ABOVE_HOURLY_MARGIN' if t>n+1e-10 else 'NO_HEATING_MARGIN' if fh>0 and fch is None else 'FC_ABOVE_ONE' if max(fch or 0,fcw or 0)>1+1e-10 else 'OK'
   ph=pw=eh=ew=None
   if reason=='OK':
    ph=factor(m['large'],m['buffer'],m['rating'],min(fch,1)) if fch is not None else None;pw=factor(m['large'],m['buffer'],m['rating'],min(fcw,1)) if fcw is not None else None
    eh=ew=0.
    for x in cc:
     for svc,pl,mg,cls in [('H',ph,mh,'daily'),('W',pw,mw,'hourly')]:
      q=x['heat'+svc]
      if not q:continue
      sink=x['sink'+svc];lift=sink-x[cls];assert lift>0
      cop=m['f0']*(273.15+sink)/lift*pl*(1+.2*(1-mg) if m['mod'] else 1);assert cop>=1
      drive=q/cop;eq((q-drive)+drive,q)
      if svc=='H':eh+=drive
      else:ew+=drive
   r=by.pop((m['id'],m['month'],policy,k));rs.append(r)
   for name,v in dict(hoursH=n,hoursW=n,fcHoursH=nd,fullH=fh,fullW=fw,rawMgH=rh,rawMgW=rw,mgH=mh,mgW=mw,runtimeH=th,runtimeW=tw,fcH=fch,fcW=fcw,plH=ph,plW=pw,electricityH=eh,electricityW=ew,reason=reason,valid=reason=='OK').items():eq(r[name],v)
  eq(covered[0],sum(x['heatH'] for x in c));eq(covered[1],sum(x['heatW'] for x in c));ok=all(r['valid'] for r in rs);a=mb[m['id'],m['month'],policy];eq(a['valid'],ok);eq(a['invalidGroups'],sum(not r['valid'] for r in rs))
  for svc in ['H','W']:
   for field in ['electricity','runtime']:eq(a[field+svc],sum(r[field+svc] for r in rs) if ok else None)
  if ok and m['priorHeb'] is not None:eq(a['heb'],a['electricityH']+a['electricityW']+m['aux'])
assert not by

def write(name,rows):
 with (E/name).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
ref={(r['climate'],r['service']):(float(r['electricity_min']),float(r['electricity_max'])) for r in csv.DictReader(refs.open())}
byannual=collections.defaultdict(list)
for a in months:byannual[a['id'],a['policy']].append(a)
annual=[]
for (i,p),a in sorted(byannual.items()):
 assert len(a)==12;ok=all(x['valid'] for x in a);h=sum(x['electricityH'] for x in a) if ok else None;w=sum(x['electricityW'] for x in a) if ok else None;refcase=i.startswith('MAX');cl='reference' if '-RK-' in i else 'site'; hpass=not refcase and ok and ref[cl,'Heating'][0]<=h<=ref[cl,'Heating'][1];wpass=not refcase and ok and ref[cl,'DHW'][0]<=w<=ref[cl,'DHW'][1]
 annual.append(dict(id=i,policy=p,validMonths=sum(x['valid'] for x in a),annualValid=ok,electricityH=h,electricityW=w,runtimeH=sum(x['runtimeH'] for x in a) if ok else None,runtimeW=sum(x['runtimeW'] for x in a) if ok else None,maxFc=max(x['maxFc'] for x in a),maxRawMg=max(x['maxRawMg'] for x in a),maxMg=max(x['maxMg'] for x in a),highPartLoadGroups=sum(x['highPartLoad'] for x in a),heatingReferencePass=hpass,dhwReferencePass=wpass,bothCarrierPass=hpass and wpass,HEB=sum(x['heb'] for x in a)/192 if ok and refcase else None,publishedHEB=13.45 if refcase else None))
write('B11N_ANNUAL.csv',annual);write('B11N_MONTHLY.csv',months)
valid={(a['id'],a['policy']):a for a in annual if a['annualValid']};pairs=[]
for i,p in sorted(valid):
 if not i.startswith('T48-RK-'):continue
 sk=i.replace('T48-RK-mixed-','T48-SK-site-').replace('T48-RK-site-','T48-SK-site-')
 if (sk,p) not in valid:continue
 ranges=[]
 for name,cl in [(i,'reference'),(sk,'site')]:
  for s,k in [('Heating','electricityH'),('DHW','electricityW')]:
   lo,hi=ref[cl,s];en=valid[name,p][k];ranges.append((.30*en/hi,.30*en/lo))
 lo=max(x[0] for x in ranges);hi=min(x[1] for x in ranges)
 pairs.append(dict(RK=i,SK=sk,policy=p,lower_f0=lo,upper_f0=hi,continuousFeasible=lo<=hi,registeredFeasible=any(lo<=v<=hi for v in [.30,.36,.38,.42])))
write('B11N_COMMON_F0_FEASIBILITY.csv',pairs)
# Reference sizing bounds on frozen receipt demand; not normative equipment sizes.
rb=[]
for rating in [8,12]:
 for p in policies:
  rs=[g['receipt'] for g in groups if g['id']==f'MAX-REFERENCE-{rating}kW' and g['policy']==p];need=max(rating*max((r['fullH']+r['fullW'])/r['hoursW'] if r['hoursW'] else float('inf'),r['fcH'] or 0,r['fcW'] or 0) for r in rs)
  rb.append(dict(rating_kW=rating,policy=p,minimum_uniform_rating_for_receipts_kW=need,admissible=all(r['valid'] for r in rs)))
write('B11N_REFERENCE_RATING_BOUNDS.csv',rb)
pol=[]
for p in policies:
 a=[x for x in annual if x['policy']==p];m=[x for x in months if x['policy']==p];t=[x for x in a if x['id'].startswith('T48')];r=[x for x in a if x['id'].startswith('MAX')];pol.append(dict(policy=p,monthlyStates=len(m),validMonths=sum(x['valid'] for x in m),annualT48=len(t),validAnnualT48=sum(x['annualValid'] for x in t),validAnnualReference=sum(x['annualValid'] for x in r),invalidGroups=sum(x['invalidGroups'] for x in m),jointCarrierMatches=sum(x['bothCarrierPass'] for x in t),heatingMatches=sum(x['heatingReferencePass'] for x in t),dhwMatches=sum(x['dhwReferencePass'] for x in t)))
write('B11N_POLICY_SUMMARY.csv',pol)
summary=dict(independentChecks=checks,maxError=err,inputMonths=len(inputs),groups=len(groups),monthlyStates=len(months),annualStates=len(annual),validAnnual=sum(a['annualValid'] for a in annual),invalidGroups=sum(not g['receipt']['valid'] for g in groups),pairedComplete=len(pairs),commonF0Feasible=sum(x['continuousFeasible'] for x in pairs),bothCarrierMatches=sum(x['bothCarrierPass'] for x in annual),policies=pol,statutoryAdmission='HOLD')
(E/'B11N_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
