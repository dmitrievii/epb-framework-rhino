#!/usr/bin/env python3
"""Independent V4 absorption audit. No production imports or target-derived forward parameters.
Run with cumulative source zip, B12M evidence zip, output directory and optional original PDF directory.
"""
import argparse,csv,hashlib,json,math,re,subprocess,zipfile
from pathlib import Path
DAYS=(31,28,31,30,31,30,31,31,30,31,30,31)
TOL=.00501
S=math.fsum

def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def load(z,p):return json.loads(z.read(p).decode('utf-8-sig'))
def save(out,name,rows):
    with (out/('B12O_'+name+'.csv')).open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def period(g,a,reciprocal):
    # Eq5–7, inverse gain/loss ratio. Positive historical states only.
    if len(g)!=12 or len(a)!=12 or min(g)<=0 or min(a)<=0:raise ValueError('invalid gain state')
    inv=[1/x for x in g]; fs=[]
    for i,(x,n) in enumerate(zip(inv,a)):
        limit=n/(n+1) if reciprocal else (n+1)/n
        lo,hi=sorted(((inv[(i-1)%12]+x)/2,(inv[(i+1)%12]+x)/2))
        if hi<=limit:f=1.
        elif lo>=limit:f=0.
        elif x>limit:f=.5*(limit-lo)/(x-lo)
        else:f=.5+.5*(limit-x)/(hi-x)
        if not 0<=f<=1:raise ValueError('invalid interpolation')
        fs.append(f)
    return fs

def forward(q,usage,daily,area,spread,fractions):
    if not all(len(x)==12 for x in (q,usage,daily,fractions)):raise ValueError('monthly arrays required')
    if not all(math.isfinite(x) and x>=0 for x in q+usage+daily+fractions) or not all(0<=x<=1 for x in fractions) or area<=0 or spread<=0:raise ValueError('invalid inputs')
    # H5058 Eq1,2,3,16–18. Positive building-demand policy is conditional.
    u=[1.25*1.1*x if f>0 else 0. for x,f in zip(q,fractions)]
    uncovered=[1.25*1.1*x-y for x,y in zip(q,u)]
    heat=[x/(.71*1.20) for x in u]
    hours=[n*d*f for n,d,f in zip(usage,daily,fractions)]
    cap=200*(1+1/.71); rp=cap*.033*.31; annualrej=rp*S(hours)
    rej=[annualrej*x/S(u) if S(u)>0 else (rp*h) for x,h in zip(u,hours)]
    pressure=120*(15+.08*area)*1.3+(40+10+0)*1000
    flow=cap/(spread*4.19*1000); hyd=pressure*flow/1000;fe=(1.25+math.sqrt(.2/hyd))*1.2
    pumps=[];beta=[];direct=[];status=[]
    for x,h in zip(u,hours):
        if x==0:pumps.append(0.);beta.append(0.);direct.append(0.);status.append('ZERO_LOAD_DIGITAL_LIMIT');continue
        if h<=0:raise ValueError('positive pump load with no hours')
        b=x/(cap*h); beta.append(b);pumps.append(hyd*fe*(.85*x/cap+.15*h));direct.append(hyd*h*b*fe*(.85+.15/b));status.append('CAPACITY_TIME_EXCEEDED' if b>1 else 'ACTIVE')
    final=[a+b+c for a,b,c in zip(heat,rej,pumps)]
    return locals()

def verify_pdfs(norms,oracle,cert):
    pat=r'(?<!\d)(?:\d{1,3}(?:[ \xa0]\d{3})+|\d+),\d{2}(?!\d)'
    def nums(s):return [float(v.replace(' ','').replace('\xa0','').replace(',','.')) for v in re.findall(pat,s)]
    def blocks(p):
        raw=subprocess.check_output(['pdftotext','-layout',str(p),'-'],text=True)
        t=re.split(r'^Tabelle (\d+) [—–] ','\n'.join(x.lstrip(' ') for x in raw.splitlines()),flags=re.M)
        return {int(t[i]):t[i+1] for i in range(1,len(t),2)}
    rows=[];p=norms/'OENORM_H_5058-2_2025_10_15_de.pdf';assert sha(p)==oracle['sourcePdfSha256'];b=blocks(p)
    for t in oracle['resultTables']:
        if t['variant']!=4:continue
        n=t['tableNumber'];count=0
        for m,row in list(t['monthly'].items())+[('Summe',t['sum'])]:
            v=nums(re.search(r'^'+re.escape(m)+r'\s+([^\n]+)',b[n],re.M)[1]);assert len(v)==7
            for k,x in zip(t['columns'],v):assert row[k]==x,(n,m,k,x,row[k]);count+=1
        rows.append(dict(document=p.name,sha256=sha(p),table=n,cells=count,status='PASS'))
    p=norms/'OENORM_H_5050-2_2026_11_01_de.pdf';b=blocks(p)
    for cl in ('reference','site'):
        t=cert['tables'][cl]
        n=t['tableNumber']; v=[nums(line) for line in b[n].splitlines()];v=[x for x in v if len(x)==10];assert len(v)==4
        for k,vals in zip(('PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'),v):
            for col,x in zip(t['columns'],vals):assert t['rows'][k][col]==x,(n,k,col,x)
        rows.append(dict(document=p.name,sha256=sha(p),table=n,cells=40,status='PASS'))
    return rows

def main():
    p=argparse.ArgumentParser();p.add_argument('source',type=Path);p.add_argument('b12m_evidence',type=Path);p.add_argument('out',type=Path);p.add_argument('--norms',type=Path);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=True)
    with zipfile.ZipFile(a.source) as z:
        assert z.testzip() is None
        o=load(z,'validation/AT2025_IMMUTABLE_ORACLE/H5058_2_2025/oracle.json');c=load(z,'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json');hist=load(z,'validation/H5058_2_2025/h5058-2-alpha32-production-results.json');factors=load(z,'validation/H5050_2_2025/oib-rl6-2025-conversion-factors.json')
    with zipfile.ZipFile(a.b12m_evidence) as z:
        assert z.testzip() is None
        f=next(x for x in load(z,'B12M_COMPILED.json') if x['id']=='41' and x['mode']=='baseline' and x['climate']=='Reference')
    area=f['area'];usage=f['usage'];daily=f['hours'];cert=next(x for x in c['resultSets'] if x['combination']=='43'); historical=next(x for x in hist['results'] if x['Variant']==4)
    checks=0;maxdelta=0.
    def eq(x,y):
        nonlocal checks,maxdelta
        d=abs(x-y);maxdelta=max(maxdelta,d);checks+=1
        assert d<=max(1e-9,1e-12*max(abs(x),abs(y))),(x,y,d)
    monthly=[];annual=[];hydrows=[];bridges=[];ownership=[];periodrows=[];upstream=[];bounds=[];guards=0
    for args in [([0.]*11,usage,daily,area,2,[0.]*12),([0.]*12,usage,daily,area,0,[0.]*12),([0.]*12,usage,daily,area,2,[2.]*12)]:
        try:forward(*args)
        except ValueError:guards+=1
        else:raise AssertionError("invalid state accepted")
    zero=forward([0.]*12,usage,daily,area,2,[0.]*12);eq(S(zero["final"]),0.)
    for r in historical['Climates']:
        cl=r['Climate'];base=next(t for t in o['resultTables'] if t['variant']==4 and t['climate']==cl and t['surface']=='base');target=next(t for t in o['resultTables'] if t['variant']==4 and t['climate']==cl and t['surface']=='final');months=list(base['monthly']);q=r['B8110']['CoolingDemand'];active=[float(x>0) for x in q]
        for i,m in enumerate(months):
            b=base['monthly'][m];upstream.append(dict(climate=cl,month=m,archived_Qc=q[i],printed_Qc=b['Qc'],Qc_delta=q[i]-b['Qc'],Qc_match=abs(q[i]-b['Qc'])<=TOL,archived_Qh_star=r['H5056']['UsefulSpaceHeatingDemand'][i],printed_Qh_star=b['Qh_star'],Qh_star_delta=r['H5056']['UsefulSpaceHeatingDemand'][i]-b['Qh_star']))
        frac={'positive_building_demand':active,'legacy_inverse_threshold':period(r['B8110']['GainLossRatioCooling'],r['B8110']['NumericalParameterCooling'],False),'reciprocal_threshold':period(r['B8110']['GainLossRatioCooling'],r['B8110']['NumericalParameterCooling'],True)}
        # Forward policies fixed before reading numerical targets. Archived upstream Qc only.
        configurations=[]
        for basis,ar in [('BF',.8*area),('BGF',area)]:
            for spread in (2.,6.):configurations.append((basis,spread,'positive_building_demand',forward(q,usage,daily,ar,spread,active)))
        for pol in ('legacy_inverse_threshold','reciprocal_threshold'):
            configurations.append(('BF',6.,pol,forward(q,usage,daily,.8*area,6.,frac[pol])))
        for basis,spread,pol,v in configurations:
            ident=dict(climate=cl,area_basis=basis,spread_K=spread,calendar_policy=pol)
            eq(S(v['rej']),v['annualrej']);eq(S(v['heat'])*.852,S(v['u']));eq(S(v['pumps']),S(v['direct']));eq(S(v['final']),S(v['heat'])+S(v['rej'])+S(v['pumps']))
            for i,m in enumerate(months):
                eq(v['heat'][i]*.852,v['u'][i]);eq(v['pumps'][i],v['direct'][i]);eq(v['final'][i],v['heat'][i]+v['rej'][i]+v['pumps'][i])
                hydrows.append(dict(**ident,month=m,pressure_pa=v['pressure'],design_capacity_kw=v['cap'],flow_m3_s=v['flow'],hydraulic_kw=v['hyd'],effort_factor=v['fe'],hours=v['hours'][i],beta=v['beta'][i],pump_kwh=v['pumps'][i],state=v['status'][i],unallocated_corrected_cooling_kwh=v['uncovered'][i]))
            eq(v['flow']*spread*4190,v['cap']);eq(v['hyd'],v['pressure']*v['flow']/1000)
            comps={'QC_AKM_heat':v['heat'],'QC_rejection':v['rej'],'Qkon_pump':v['pumps'],'Qmech_pump':[0.]*12,'QU_Vent':[0.]*12,'QLF_c':[0.]*12,'QKEB':v['final']}
            for k,vals in comps.items():
                expected=[target['monthly'][m][k] for m in months];ds=[x-y for x,y in zip(vals,expected)]
                for m,x,y,d in zip(months,vals,expected,ds):monthly.append(dict(**ident,month=m,component=k,calculated_kwh=x,published_kwh=y,delta_kwh=d,match=abs(d)<=TOL))
                annual.append(dict(**ident,component=k,calculated_kwh=S(vals),published_kwh=target['sum'][k],delta_kwh=S(vals)-target['sum'][k],monthly_matches=sum(abs(x)<=TOL for x in ds),annual_match=abs(S(vals)-target['sum'][k])<=TOL,max_monthly_delta=max(map(abs,ds))))
            if basis=='BF' and pol=='positive_building_demand':
                # Beta <= 1 implies t >= Q/cap; the minimum energy is P_hyd*f_e*Q/cap.
                tmin=S(v['u'])/v['cap']; emin=v['hyd']*v['fe']*tmin; expected=target['sum']['Qkon_pump'];bounds.append(dict(**ident,minimum_capacity_hours=tmin,minimum_pump_kwh=emin,full_calendar_pump_kwh=S(v['pumps']),published_pump_kwh=expected,inside_annual_envelope=emin-TOL<=expected<=S(v['pumps'])+TOL,maximum_beta=max(v['beta'])))
            if basis=='BF' and spread==6 and pol=='positive_building_demand':
                for i,m in enumerate(months):
                    # No double counting: delivered heat is either external final energy OR internal generator output.
                    ownership.append(dict(climate=cl,month=m,absorber_required_heat_kwh=v['heat'][i],useful_generator_cooling_kwh=v['u'][i],ideal_thermal_rejection_kwh=v['heat'][i]+v['u'][i],external_cooling_aux_electricity_kwh=v['rej'][i]+v['pumps'][i],external_heat_direct_purchase_kwh=v['heat'][i],shared_generator_internal_transfer_kwh=v['heat'][i],shared_generator_external_fuel='UNRESOLVED_EFFICIENCY_AND_LOSS_OWNERSHIP',external_heat_if_shared_generator_kwh=0.))
                ht=S(v['heat']);el=S(v['rej'])+S(v['pumps']);table=cert['tables'][cl]
                fac={x['carrier']:x for x in factors['rows']};elec=fac['Electricity'];keys={'PEB_total':'primaryTotal','PEB_nonrenewable':'primaryNonRenewable','PEB_renewable':'primaryRenewable','CO2eq':'co2eq_g_per_kWh'}
                for carrier in ('Electricity','DistrictHeatRenewable','DistrictHeatChp','DistrictHeatNonRenewable'):
                    for row,key in keys.items():
                        unit=1000 if row=='CO2eq' else 1
                        result=(ht*fac[carrier][key]+el*elec[key])/area/unit; ref=table['rows'][row]['KEB'];bridges.append(dict(climate=cl,carrier_hypothesis=carrier,indicator=row,calculated_specific=result,published_specific=ref,delta=result-ref,match=abs(result-ref)<=TOL,heat_input_kwh=ht,aux_electricity_kwh=el,source_gate='CARRIER_UNRESOLVED'))
                eq(ht+el,S(v['final']))
        for i,m in enumerate(months):
            periodrows.append(dict(climate=cl,month=m,Qc=q[i],usage_days=usage[i],daily_hours=daily[i],positive_fraction=active[i],legacy_fraction=frac['legacy_inverse_threshold'][i],reciprocal_fraction=frac['reciprocal_threshold'][i],positive_hours=active[i]*usage[i]*daily[i],legacy_hours=frac['legacy_inverse_threshold'][i]*usage[i]*daily[i],reciprocal_hours=frac['reciprocal_threshold'][i]*usage[i]*daily[i]))
    selected=[r for r in monthly if r['area_basis']=='BF' and r['spread_K']==6 and r['calendar_policy']=='positive_building_demand'];sa=[r for r in annual if r['area_basis']=='BF' and r['spread_K']==6 and r['calendar_policy']=='positive_building_demand'];assert len(selected)==168 and all(r['match'] for r in selected);assert len(sa)==14 and all(r['annual_match'] for r in sa);assert all(r['Qc_match'] for r in upstream)
    for k,rows in [('MONTHLY',monthly),('ANNUAL',annual),('HYDRAULICS',hydrows),('CARRIERS',bridges),('OWNERSHIP',ownership),('PERIOD',periodrows),('UPSTREAM',upstream),('PUMP_BOUNDS',bounds)]:save(a.out,k,rows)
    pdfrows=verify_pdfs(a.norms,o,cert) if a.norms else []
    if pdfrows:save(a.out,'SOURCE_VERIFICATION',pdfrows)
    summary=dict(stage='B12O',state='CONDITIONAL_NUMERIC_MATCH_SOURCE_HOLD',source_sha256=sha(a.source),parent_b12m_evidence_sha256=sha(a.b12m_evidence),fresh_dotnet=False,production_changes=False,configurations=12,monthly_component_comparisons=len(monthly),arithmetic_checks=checks,guard_checks=guards,max_arithmetic_delta=maxdelta,conditional_monthly_matches=sum(r['match'] for r in selected),conditional_annual_matches=sum(r['annual_match'] for r in sa),distinct_cooling_vectors=2,strict_admission=0,original_pdf_cells_verified=sum(r['cells'] for r in pdfrows),electricity_carrier_indicator_matches=sum(r['match'] for r in bridges if r['carrier_hypothesis']=='Electricity'),hydraulic_source_conflict='18/20 printed vs 6 K match',h5056_baseline='82/113 inherited, not rerun')
    (a.out/'B12O_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
