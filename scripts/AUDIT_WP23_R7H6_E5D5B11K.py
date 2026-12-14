#!/usr/bin/env python3
"""Independent Eq74/38/149, Eq101/107/109/114/118 and service-pump audit.
Uses B11K compiled upstream thermal/calendar receipts, not an independent building simulation.
Reference values enter only the final comparator. Exact rational polygon intersections, no optimizer.
"""
import collections, csv, hashlib, itertools, json, math, sys
from fractions import Fraction as F
from pathlib import Path
root,ev=map(Path,sys.argv[1:3]); checks=collections.Counter(); maxerr=0.
def ck(k,a,b,tol=1e-8):
 global maxerr
 e=abs(a-b); assert math.isfinite(e) and e<=tol,(k,a,b,e); checks[k]+=1; maxerr=max(maxerr,e)
def write(name,rows):
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
monthly=[];annual=[];candidates=[];indicators=[];allsets=[];reg=[]
for sink,buf in itertools.product(('legacy','monthly','interval'),('hp','boiler')):
 name=f'{buf}-{sink}';path=ev/name; data=json.load((path/'service-balance-trace.json').open()); assert len(data)==2
 assert (ev/(name+'.exit')).read_text().strip()=='2'
 for t in data:
  a=t['data']['b11kAudit'];z=t['data']['zone'];eq=a['equipment'];inp=a['inputs'];receipts=a['receipts'];id=t['id'];cl='reference' if id.endswith('REAL_REFERENCE') else 'site';assert not a['statutoryAdmission'] and not z['validationCaseNumericallyAccepted'] and len(inp)==len(receipts)==12
  pb,ph,bf=eq['boilerCombinedRatingKw'],eq['hpRatingKw'],eq['referenceFloorArea'];assert pb==ph==8;ck('BF',bf,153.6);ck('separate_h_buffer',eq['heatingBufferLitres'],200);ck('separate_dhw_buffer',eq['dhwStorageLitres'],384)
  H=[max(0,m['requiredHeatingBeforeHp']-m['hpHeatingEnvironmental']-m['hpHeatingElectricity']) for m in inp];W=[max(0,m['requiredDhwBeforeHp']-m['hpDhwEnvironmental']-m['hpDhwElectricity']) for m in inp]; H=[0 if x<=1e-8 else x for x in H];W=[0 if x<=1e-8 else x for x in W];cycH=.5*.7*min(.5,150/(1.25*bf)**.9);cycW=.5*.7*min(.8,5/(1.25*bf)**.35);hd=sum(m['heatingDays'] for m in inp);cd=sum(m['strictColdHours'] for m in inp)/24; annualh=sum(H);pump=.001*(45+.110*bf);store=.001*(44+.076*bf);result=[]
  # Verify actual compiled source-cell margins and monthly heat partitions rather than assuming input shares.
  for i,(m,r) in enumerate(zip(inp,receipts)):
   assert m['month']==r['month']==i+1 and not r['statutoryAdmission']; s=z['finalBalance']['serviceBalanceMonths'][i];cells=[c for c in z['bivalentJointCells'] if c['month']==i+1];counts=collections.Counter()
   for c in cells:counts[c['dailyClass']]+=c['calendarHours']
   scale=m['heatingDays']/sum(counts.values());rounded=sum(max(0,20-j)*h*scale for j,h in counts.items());cold=sum(max(0,20-j)*h*scale for j,h in counts.items() if j<-2);exact=22*counts[-2]*scale;hours=sum(h for j,h in counts.items() if j<-2)*24*scale
   ck('rounded_hgt',rounded,m['roundedDegreeDays']);ck('cold_hgt',cold,m['roundedColdDegreeDays']);ck('exact_hgt',exact,m['exactClassDegreeDays']);ck('cold_hours',hours,m['strictColdHours']);ck('inclusive_hours',hours+counts[-2]*24*scale,m['inclusiveColdHours']);ck('pre_hp_H',m['requiredHeatingBeforeHp'],s['requiredHeating']);ck('pre_hp_W',m['requiredDhwBeforeHp'],s['requiredDhw']);ck('heat_HP_H',sum(c['heatingHeat'] for c in cells),m['hpHeatingElectricity']+m['hpHeatingEnvironmental']);ck('heat_HP_W',sum(c['dhwHeat'] for c in cells),m['hpDhwElectricity']+m['hpDhwEnvironmental']);ck('hp_H_runtime',sum(c['heatingRuntime'] for c in cells),m['hpHeatingRuntime']);ck('hp_W_runtime',sum(c['dhwRuntime'] for c in cells),m['hpDhwRuntime'])
   h,w=H[i],W[i];p=cold/rounded if rounded else 0;pr=cold/m['rawDegreeDays'] if m['rawDegreeDays']>0 else 0;pi=(cold+exact)/m['rawDegreeDays'] if m['rawDegreeDays']>0 else 0;rt=(h+w)/pb;ck('physical_split',h,m['requiredHeatingBeforeHp']*p);ck('DHW_all_hp',w,0);fracW=w/(h+w) if h+w else 0;fracH=h/(h+w) if h+w else 0;mean=max(40,m['meanHeatingTemperature']+(45-m['meanHeatingTemperature'])*fracW);ready=max(m['usageDays'],m['heatingDays'])*24-rt;sl=pb*.04*(mean-20)/50*ready;op=(1.08/.73-1)*(h+w);ch=cycH*m['heatingDays']/hd*annualh if hd else 0;cw=cycW*w;loss=sl+op+.6*(ch+cw);unallocated=loss if not h+w else 0;coldready=hours-rt;coldsl=pb*.04*(max(40,m['meanHeatingTemperature'])-20)/50*coldready;coldcy=cycH*hours/24/cd*annualh if cd else 0;hpheat=m['hpHeatingElectricity']+m['hpHeatingEnvironmental'];boilerpump=pump*rt;hppump=pump*m['hpHeatingRuntime'];bufferact=store*m['hpHeatingRuntime'];bufferrated=store*hpheat/ph
   ex=dict(eq74ResidualHeating=h,eq38ResidualDhw=w,exclusiveNormalizedShare=p,exclusiveRawShare=pr,inclusiveRawShare=pi,literal149Normalized=h*p,literal149RawExclusive=h*pr,literal149RawInclusive=h*pi,uncoveredNormalized=h*(1-p),uncoveredRawExclusive=h*(1-pr),uncoveredRawInclusive=h*(1-pi),legacyMixedEq101Basis=h+m['requiredDhwBeforeHp'],legacyBoilerRuntime=h/pb,eq107IfMixedBasis=(h+m['requiredDhwBeforeHp'])/pb,runtimeMismatch=m['requiredDhwBeforeHp']/pb,ownedEq107Runtime=rt,combinedStandbyHours=ready,combinedMeanTemperature=mean,combinedStandbyLoss=sl,operatingLoss=op,heatingCyclingLoss=ch,dhwCyclingLoss=cw,combinedLoss=loss,combinedAllocatedHeatingLoss=loss*fracH,combinedAllocatedDhwLoss=loss*fracW,combinedUnallocatedLoss=unallocated,coldClassStandbyHours=coldready,coldClassStandbyLoss=coldsl,coldClassCyclingLoss=coldcy,separateColdHeatingWood=h+op+coldsl+coldcy,hydronicPumpPowerKw=pump,bufferPumpPowerKw=store,boilerCirculationAux=boilerpump,hpCirculationAux=hppump,hpBufferActualRuntimeAux=bufferact,hpBufferRatedRuntimeAux=bufferrated,knownHeatingAuxActual=boilerpump+hppump+bufferact,knownHeatingAuxRated=boilerpump+hppump+bufferrated)
   for k,v in ex.items():ck(k,v,r[k])
   ck('loss_ownership_sum',loss,r['combinedAllocatedHeatingLoss']+r['combinedAllocatedDhwLoss']+r['combinedUnallocatedLoss']);ck('DHW_charging_candidate',m['legacyDhwAux'],store*2.5*s['usefulDhw']/ph)
   # Independent inherited loss replay: combined temperature/share uses full pre-HP DHW, but operation uses only backup H.
   ww=m['requiredDhwBeforeHp'];fww=ww/(h+ww);lt=max(40,m['meanHeatingTemperature']+(45-m['meanHeatingTemperature'])*fww);ll=pb*.04*(lt-20)/50*(max(m['usageDays'],m['heatingDays'])*24-h/pb)+op+.6*ch;ck('legacy_lossH',m['legacyHeatingLoss'],ll*(1-fww));ck('legacy_lossW',m['legacyDhwLoss'],ll*fww)
   row=dict(case=name,id=id,climate=cl,month=i+1,**{k:v for k,v in m.items() if k!='month'},**ex);monthly.append(row);result.append(row)
  total=lambda k:sum(r[k] for r in result);ck('annual_cold_cycling',total('coldClassCyclingLoss'),cycH*annualh if cd else 0);ck('annual_combined_heating_cycling',total('heatingCyclingLoss'),cycH*annualh if hd else 0)
  row=dict(case=name,id=id,climate=cl,**{k:total(k) for k in ('requiredHeatingBeforeHp','requiredDhwBeforeHp','hpHeatingElectricity','hpDhwElectricity','hpHeatingRuntime','hpDhwRuntime','eq74ResidualHeating','eq38ResidualDhw','literal149Normalized','literal149RawExclusive','literal149RawInclusive','uncoveredNormalized','uncoveredRawExclusive','uncoveredRawInclusive','legacyBoilerRuntime','eq107IfMixedBasis','runtimeMismatch','ownedEq107Runtime','combinedLoss','combinedAllocatedHeatingLoss','combinedAllocatedDhwLoss','combinedUnallocatedLoss','coldClassStandbyLoss','coldClassCyclingLoss','operatingLoss','separateColdHeatingWood','legacyHeatingLoss','legacyDhwLoss','legacyHeatingAux','legacyDhwAux','hpCirculationAux','boilerCirculationAux','hpBufferActualRuntimeAux','hpBufferRatedRuntimeAux','knownHeatingAuxActual','knownHeatingAuxRated')},unallocated_months=sum(r['combinedUnallocatedLoss']>1e-8 for r in result),source_closed=False);annual.append(row)
  # These are conditional physical-accounting replays, not replacements of the forward monthly result.
  for policy in ('legacy','separate_cold_actual','separate_cold_rated'):
   phh=total('hpHeatingElectricity');pww=total('hpDhwElectricity');wh=total('eq74ResidualHeating')+total('legacyHeatingLoss') if policy=='legacy' else total('separateColdHeatingWood');ww=total('legacyDhwLoss') if policy=='legacy' else 0;ah=total('legacyHeatingAux') if policy=='legacy' else total('knownHeatingAuxActual' if policy.endswith('actual') else 'knownHeatingAuxRated');aw=total('legacyDhwAux');heb=phh+pww+wh+ww+ah+aw
   if policy=='legacy':ck('legacy_HEB',heb,z['annualHeatingEnergyDemandKilowattHours'])
   candidates.append(dict(case=name,id=id,climate=cl,policy=policy,electricityH=phh,electricityDhw=pww,woodH=wh,woodDhw=ww,auxH=ah,auxDhw=aw,HEB=heb,HEB_specific=heb/192,source_closed=False))
  allsets.append((name,id))
# Directly transcribed from H5050-2:2026-11-01 p41 Tables112/113, independently checked against the 2025 immutable rows.
# Columns HEB_TW, HEB_TW_HE, HEB_RH, HEB_RH_HE, HEB, HHSB, BelEB, KEB, EEB; rows total/nren/ren/CO2.
printed={'reference':[[9.04,.19,13.04,2.30,24.57,19.86,0,0,44.44],[2.17,.06,1.95,.69,4.87,5.97,0,0,10.84],[6.87,.13,11.09,1.61,19.71,13.89,0,0,33.60],[.35,.01,.27,.12,.75,1.03,0,0,1.78]],'site':[[10.89,.19,23.28,3.02,37.37,19.86,0,0,57.24],[2.29,.06,2.99,.91,6.24,5.97,0,0,12.21],[8.60,.13,20.29,2.11,31.13,13.89,0,0,45.02],[.36,.01,.38,.16,.90,1.03,0,0,1.93]]}
keys=['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'];cols=['HEB_TW','HEB_TW_HE','HEB_RH','HEB_RH_HE','HEB','HHSB','BelEB','KEB','EEB'];services={'Heating':2,'DHW':0,'Heating_aux':3,'DHW_aux':1}
old=json.load((root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').open());rs=next(x for x in old['resultSets'] if x['tables']['reference']['tableNumber']==112);assert rs['combination']=='33' and rs['tables']['site']['tableNumber']==113
for cl in printed:
 for ri,k in enumerate(keys):
  for ci,col in enumerate(cols):ck('2025_2026_same_indicator',printed[cl][ri][ci],rs['tables'][cl]['rows'][k][col],0)
factors=json.load((root/'validation/H5050_2_2025/oib-rl6-2025-conversion-factors.json').open())['rows'];fac={r['carrier']:r for r in factors};fkeys=['primaryTotal','primaryNonRenewable','primaryRenewable','co2eq_g_per_kWh'];coef=[tuple(F(str(fac[c][k]))/(1000 if k=='co2eq_g_per_kWh' else 1) for c in ('Electricity','SolidBiogenic')) for k in fkeys];area=192;tol=F(5,1000);bounds={};boundrows=[];vertices=[]
for cl in printed:
 for service,i in services.items():
  ref=[F(str(r[i])) for r in printed[cl]]; constraints=[(-F(1),F(0),F(0)),(F(0),-F(1),F(0))]
  if service.endswith('aux'):constraints.append((F(0),F(1),F(0)))
  for (a,b),v in zip(coef,ref):constraints.extend([(a,b,area*(v+tol)),(-a,-b,-area*(v-tol))])
  verts=set()
  for (a,b,c),(d,e,f) in itertools.combinations(constraints,2):
   det=a*e-b*d
   if det==0:continue
   x,y=(c*e-b*f)/det,(a*f-c*d)/det
   if all(g*x+h*y<=j for g,h,j in constraints):verts.add((x,y))
  assert verts,(cl,service,'infeasible source intervals')
  for x,y in sorted(verts):vertices.append(dict(climate=cl,service=service,electricity_kwh=float(x),wood_kwh=float(y),electricity_rational=str(x),wood_rational=str(y)))
  vals=[[x for x,y in verts],[y for x,y in verts],[x+y for x,y in verts]];lohi=[float(v) for a in vals for v in (min(a),max(a))];bounds[cl,service]=(lohi,ref);boundrows.append(dict(climate=cl,service=service,electricity_min=lohi[0],electricity_max=lohi[1],wood_min=lohi[2],wood_max=lohi[3],total_min=lohi[4],total_max=lohi[5],vertices=len(verts)))
for row in candidates:
 cl=row['climate'];passes=0;carrierpasses=0
 for service,x,y in [('Heating',row['electricityH'],row['woodH']),('DHW',row['electricityDhw'],row['woodDhw']),('Heating_aux',row['auxH'],0),('DHW_aux',row['auxDhw'],0)]:
  lohi,ref=bounds[cl,service];pr=[(float(a)*x+float(b)*y)/area for a,b in coef];dp=[p-float(v) for p,v in zip(pr,ref)];match=all(abs(d)<=.005+1e-9 for d in dp);pair=lohi[0]-1e-8<=x<=lohi[1]+1e-8 and lohi[2]-1e-8<=y<=lohi[3]+1e-8;passes+=match;carrierpasses+=pair
  indicators.append(dict(case=row['case'],id=row['id'],climate=cl,policy=row['policy'],service=service,electricity=x,wood=y,electricity_min=lohi[0],electricity_max=lohi[1],wood_min=lohi[2],wood_max=lohi[3],carrier_pair_pass=pair,all_four_indicator_pass=match,max_indicator_delta=max(abs(d) for d in dp)))
 row.update(referenceHEB=19.39 if cl=='reference' else 30.51,carrier_pairs_pass=carrierpasses,service_indicator_groups_pass=passes)
 row['annual_delta']=row['HEB_specific']-row['referenceHEB']
write('B11K_MONTHLY.csv',monthly);write('B11K_ANNUAL.csv',annual);write('B11K_CANDIDATES.csv',candidates);write('B11K_CARRIER_INTERVALS.csv',boundrows);write('B11K_REFERENCE_POLYGON_VERTICES.csv',vertices);write('B11K_SERVICE_INDICATORS.csv',indicators)
# Parent reference hashes are immutable regression evidence, not forward inputs.
expected=json.load((root/'validation/H5056_2_2025/b11k-parent-regression-hashes.json').open());nreg=0
for name,item in expected.items():
 for fname,meta in item.items():
  p=ev/name/fname;actual=sha(p);assert actual==meta['sha256'],(name,fname,'regression drift');nreg+=meta['rows'];reg.append(dict(case=name,file=fname,sha256=actual,rows=meta['rows']))
(ev/'B11K_REGRESSION.json').write_text(json.dumps(dict(parent='B11J',preserved_rows=nreg,files=reg),indent=2)+'\n')
summ=dict(compiled_annual_states=len(annual),compiled_monthly_states=len(monthly),independent_checks=sum(checks.values()),max_arithmetic_error=maxerr,check_counts=dict(checks),parent_regression_rows=nreg,source_edition_values_checked=checks['2025_2026_same_indicator'],candidate_annual_replays=len(candidates),candidate_complete_service_matches=sum(r['service_indicator_groups_pass']==4 for r in candidates),candidate_annual_HEB_matches=sum(abs(r['annual_delta'])<=.005 for r in candidates),statutory_admission='HOLD',normative_pass=0)
(ev/'B11K_SUMMARY.json').write_text(json.dumps(summ,indent=2)+'\n');print(json.dumps(summ,indent=2))
