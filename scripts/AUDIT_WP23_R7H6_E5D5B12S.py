#!/usr/bin/env python3
"""Independent checks of compiled reference-only receipts. No oracle-derived solver inputs."""
import argparse, csv, json, math, collections, hashlib
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('parent_runs',type=Path);p.add_argument('runs',type=Path);p.add_argument('out',type=Path);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=True)
checks=collections.Counter(); months=[]; annual=[]; regress=[]; union=collections.defaultdict(list)
A='H5056_2_FINAL_RECERTIFICATION_113.csv'; M='H5056_2_MONTHLY_1356.csv'; T='maximum-reference-trace.json'
def ck(label,test):
    assert test,label
    checks[label]+=1
def near(label,x,y,tol=1e-8):ck(label,math.isfinite(x) and math.isfinite(y) and abs(x-y)<=tol)
def readcsv(root,mode,name):return list(csv.DictReader((root/mode/name).open()))
def trace(root,mode):return {x['id']:x['data'] for x in json.loads((root/mode/T).read_text())}
def vals(o,k):return list(o[k].values())
def z(r):return r['heating']['zones'][0]
def ref(t):return t['parent']['reference']
def save(name,rows):
    with (a.out/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
# Same four routes as B12R, compare every cell. Extra B12S probes do not alter this census.
for mode in ('consolidated','conventional','printed','hp-default-rating'):
    for name in (A,M):
        old=readcsv(a.parent_runs,mode,name);new=readcsv(a.runs,mode,name);ck('regression row count',len(old)==len(new))
        diff=0
        for x,y in zip(old,new):
            ck('regression case/month identity',x['id']==y['id'] and x.get('month')==y.get('month'))
            fields={k for k in x if x[k]!=y[k]};diff+=bool(fields)
            ck('only intended numerical changes',not fields or mode=='hp-default-rating' and fields<=({'actual_annual_specific','annual_delta','monthly_max_delta_kwh'} if name==A else {'actual_heb_kwh','delta_kwh'}))
            if name==A:union[y['id']].append((mode,y))
        regress.append(dict(mode=mode,file=name,rows=len(new),changed_rows=diff,byte_identical=(a.parent_runs/mode/name).read_bytes()==(a.runs/mode/name).read_bytes()))
for name in ('h5050-phase3.33-case-census.csv','h5050-phase3.33-blocker-matrix.csv','h5050-phase3.33-branch-comparison.csv'):
    x=a.parent_runs/'h5050'/name;y=a.runs/'h5050'/name
    old=list(csv.DictReader(x.open()));new=list(csv.DictReader(y.open()));ck('H5050 regression exact',old==new)
    regress.append(dict(mode='h5050',file=name,rows=len(new),changed_rows=0,byte_identical=x.read_bytes()==y.read_bytes()))
ledger=[]
for id,v in union.items():
    ex=[(m,r) for m,r in v if r['actual_annual_specific']];matches=[m for m,r in ex if r['monthly_pass']=='True' and abs(float(r['annual_delta']))<=.00501]
    ledger.append(dict(id=id,status='MATCH' if matches else 'RESIDUAL' if ex else 'BLOCKED',executed_modes=';'.join(m for m,r in ex),matching_modes=';'.join(matches)))
counts=dict(collections.Counter(r['status'] for r in ledger));ck('unchanged four-route census',counts=={'MATCH':82,'RESIDUAL':27,'BLOCKED':4})
oldtr=trace(a.parent_runs,'hp-default-rating'); hp_vectors=[]; hp_bounds=[]
for mode in ('hp-default-rating','hp12'):
    tr=trace(a.runs,mode);mth=readcsv(a.runs,mode,M);annualrows=readcsv(a.runs,mode,A)
    for ar in annualrows:
        id=ar['id'];r=ref(tr[id]);zz=z(r);aux=zz['auxiliaryEnergy']['months'];sb=zz['finalBalance']['serviceBalanceMonths'];bf=r['preBalance']['zones'][0]['referenceFloorAreaSquareMetres'];area=r['preBalance']['zones'][0]['grossFloorAreaSquareMetres'];power=.001*(80+.195*bf);oldpower=.001*(45+.110*bf);v=[x for x in mth if x['id']==id];ck('reference guard',r['statutoryAdmission'] is False);ck('surface emitter',r['definition']['heatingEmissionAuthoring']['emitterType']==2)
        hf=vals(zz['finalBalance'],'heatingComponentKilowattHours');tf=vals(zz['finalBalance'],'dhwComponentKilowattHours');ha=vals(zz['ledger'],'auxiliaryEnergyHeating');ta=vals(zz['ledger'],'auxiliaryEnergyDhw');hwb=sum(vals(r['demand'],'heatingDemand'));ww=sum(vals(zz,'usefulDhwHeatDemandKilowattHours'))
        for i,(mr,am) in enumerate(zip(v,aux)):
            h=am['heatingRuntimeHours'];pwr=am['heatingPumpPowerKilowatts'];pump=am['heatingHydronicDistributionAuxiliaryKilowattHours'];actual=float(mr['actual_heb_kwh']);target=float(mr['expected_heb_kwh']);days=zz['heatingPeriod']['months'][i]['heatingDays'];hrs=24*zz['heatingPeriod']['months'][i]['calendarDays'];near('Table56 surface power',pwr,power);near('Eq243 runtime multiplication',pump,power*h);near('selected service energy identity',actual,hf[i]+tf[i]+ha[i]+ta[i]);ck('runtime in calendar',0<=h<=hrs+1e-8)
            possible_max=actual-pump+power*hrs # generous full calendar upper bound, not a normative alternative
            required=(target-actual+pump)/power
            active_max=actual-pump+power*24*days
            compressor=sum(c['heatingHours'] for c in zz['referenceHeatPumpCrossClassCells'] if c['month']==i+1)
            ck('compressor heating duration in calendar',0<=compressor<=hrs+1e-8)
            prior=None
            if mode=='hp-default-rating':
                oo=z(ref(oldtr[id]));oa=oo['auxiliaryEnergy']['months'][i];prior=vals(oo,'heatingEnergyDemandKilowattHours')[i];near('parent small-area power',oa['heatingPumpPowerKilowatts'],oldpower);near('unchanged pump runtime',h,oa['heatingRuntimeHours']);near('pump-only HEB change',actual-prior,(power-oldpower)*h)
                for field in ('requiredHeating','requiredDhw','baseGains','finalDhwRecovery'):near('unchanged thermal service boundary',sb[i][field],oo['finalBalance']['serviceBalanceMonths'][i][field])
                near('unchanged heating generation',hf[i],vals(oo['finalBalance'],'heatingComponentKilowattHours')[i]);near('unchanged DHW generation',tf[i],vals(oo['finalBalance'],'dhwComponentKilowattHours')[i]);near('unchanged DHW auxiliaries',ta[i],vals(oo['ledger'],'auxiliaryEnergyDhw')[i])
            months.append(dict(mode=mode,id=id,month=i+1,target=target,actual=actual,parent=prior,delta=actual-target,heating_final=hf[i],heating_aux=ha[i],dhw_final=tf[i],dhw_aux=ta[i],heating_pump_kw=power,pump_kwh=pump,pump_runtime_h=h,compressor_heating_h=compressor,required_pump_h_if_only_change=required,full_calendar_h=hrs,heating_period_h=24*days,full_calendar_max_heb=possible_max,heating_period_max_heb=active_max,full_calendar_feasible=actual-pump-.005<=target<=possible_max+.005,heating_period_feasible=actual-pump-.005<=target<=active_max+.005))
        near('annual reference aggregation',float(ar['actual_annual_specific'])*area,sum(hf)+sum(tf)+sum(ha)+sum(ta)); awz_h=(sum(hf)+sum(ha))/hwb;awz_tw=(sum(tf)+sum(ta))/ww;near('annual AWZ factor reconstruction',awz_h*hwb+awz_tw*ww,float(ar['actual_annual_specific'])*area)
        annual.append(dict(mode=mode,id=id,bgf=area,target_specific=ar['official_annual_specific'],actual_specific=ar['actual_annual_specific'],delta_specific=ar['annual_delta'],rh_final=sum(hf),rh_aux=sum(ha),dhw_final=sum(tf),dhw_aux=sum(ta),hwb=hwb,wwwb=ww,awz_rh=awz_h,awz_dhw=awz_tw))
        if mode=='hp-default-rating':hp_vectors.append([float(x['actual_heb_kwh']) for x in v]);hp_bounds.append([float(x['expected_heb_kwh']) for x in v])
ck('six actual reference vectors identical',all(v==hp_vectors[0] for v in hp_vectors));ck('six published reference vectors identical',all(v==hp_bounds[0] for v in hp_bounds))
# Mixed: annual factors do not prescribe a monthly redistribution. Compare the direct compiled service selection only.
mix=[];mixvectors={};mt=trace(a.runs,'mixed');mr=readcsv(a.runs,'mixed',M)
for ar in readcsv(a.runs,'mixed',A):
    id=ar['id'];t=mt[id];c=t['conventional'];h=t['heatPump'];cz=z(c);hz=z(h);area=c['preBalance']['zones'][0]['grossFloorAreaSquareMetres'];ck('mixed reference guard',not t['statutoryAdmission'] and not c['statutoryAdmission'] and not h['statutoryAdmission']);ck('shared zone',cz['zoneId']==hz['zoneId']);near('shared gross area',area,h['preBalance']['zones'][0]['grossFloorAreaSquareMetres']);rh=vals(cz['finalBalance'],'heatingComponentKilowattHours');ra=vals(cz['ledger'],'auxiliaryEnergyHeating');tw=vals(hz['finalBalance'],'dhwComponentKilowattHours');ta=vals(hz['ledger'],'auxiliaryEnergyDhw');hwb=sum(vals(c['demand'],'heatingDemand'));ww=sum(vals(hz,'usefulDhwHeatDemandKilowattHours'));avh=(sum(rh)+sum(ra))/hwb;avw=(sum(tw)+sum(ta))/ww;v=[x for x in mr if x['id']==id];mixvectors[id]=[]
    for i,x in enumerate(v):
        cs=cz['finalBalance']['serviceBalanceMonths'][i];hs=hz['finalBalance']['serviceBalanceMonths'][i]
        for k in ('baseGains','preBalanceDhwRecovery','finalDhwRecovery','usefulDhw'):near('shared mixed thermal inputs '+k,cs[k],hs[k])
        near('shared useful RH',vals(c['demand'],'heatingDemand')[i],vals(h['demand'],'heatingDemand')[i]);actual=float(x['actual_heb_kwh']);target=float(x['expected_heb_kwh']);near('mixed selected direct receipt',actual,rh[i]+ra[i]+tw[i]+ta[i]);near('mixed receipt vector',actual,t['selectedHEB'][i]);mixvectors[id].append(actual-target)
        mix.append(dict(id=id,month=i+1,target=target,actual=actual,delta=actual-target,rh_final=rh[i],rh_aux=ra[i],dhw_final=tw[i],dhw_aux=ta[i],shared_recoverable_dhw=cs['finalDhwRecovery'],conventional_required_heating=cs['requiredHeating'],hp_required_heating=hs['requiredHeating'],hp_required_dhw=hs['requiredDhw'],dhw_circulation_aux=hz['auxiliaryEnergy']['months'][i]['dhwDistributionAuxiliaryKilowattHours'],dhw_storage_aux=hz['auxiliaryEnergy']['months'][i]['dhwStorageAuxiliaryKilowattHours']))
    near('mixed annual AWZ factor reconstruction',avh*hwb+avw*ww,float(ar['actual_annual_specific'])*area)
    annual.append(dict(mode='mixed',id=id,bgf=area,target_specific=ar['official_annual_specific'],actual_specific=ar['actual_annual_specific'],delta_specific=ar['annual_delta'],rh_final=sum(rh),rh_aux=sum(ra),dhw_final=sum(tw),dhw_aux=sum(ta),hwb=hwb,wwwb=ww,awz_rh=avh,awz_dhw=avw))
maxpair=max(abs(x-y) for x,y in zip(mixvectors['T23-F2-MAX_REFERENCE'],mixvectors['T24-F2-MAX_REFERENCE']));ck('MFH common residual within independent rounding intervals',maxpair<=.01001)
for name,rows in [('hp-service-months.csv',months),('mixed-service-months.csv',mix),('reference-service-annual.csv',annual),('regression.csv',regress),('residual-ledger.csv',ledger)]:save(name,rows)
sample=[x for x in months if x['mode']=='hp-default-rating' and x['id']=='T46-F2-MAX_REFERENCE']; hp12=[x for x in months if x['mode']=='hp12' and x['id']=='T46-F2-MAX_REFERENCE']; summary=dict(assertions=sum(checks.values()),checks=dict(checks),union=counts,strict_admission='HOLD',mixed_mfh_pair_max_delta_kwh=maxpair,efh_old_annual_kwh=sum(x['parent'] for x in sample),efh_new_annual_kwh=sum(x['actual'] for x in sample),efh_target_monthly_sum_kwh=sum(x['target'] for x in sample),efh_full_calendar_infeasible=[x['month'] for x in sample if not x['full_calendar_feasible']],efh_heating_period_infeasible=[x['month'] for x in sample if not x['heating_period_feasible']],efh_hp12_full_calendar_infeasible=[x['month'] for x in hp12 if not x['full_calendar_feasible']],regression_rows=sum(x['rows'] for x in regress),regression_changed_rows=sum(x['changed_rows'] for x in regress),new_cases_admitted=0)
(a.out/'summary.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
