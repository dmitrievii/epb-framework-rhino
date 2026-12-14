#!/usr/bin/env python3
"""Independent PV and electrical-boundary audit, no production or target-derived parameters.
Usage: source ZIP, B12D evidence ZIP, output directory, optional --norms PDF directory.
Published outputs are read only after the forward calculation has completed.
"""
import argparse,csv,hashlib,json,math,re,subprocess,zipfile
from pathlib import Path
S=math.fsum
TOL=.00501
DAYS=(31,28,31,30,31,30,31,31,30,31,30,31)
HORIZON=(.92,.99,1.,1.,1.,1.,1.,1.,1.,.99,.96,.89)
VARIANTS={54:(5.,0.,.6,'35-without-storage'),55:(5.,0.,.7,'35-with-storage'),56:(5.,1.44,.7,'35-with-storage-and-solar-mandate'),57:(5.,1.44,.7,'35-monthly-conversion-factors')}
R='src/IVANCALC.Eaw.Normative.At2025/Resources/'
COLS=('HEB_TW','HEB_TW_HE','HEB_RH','HEB_RH_HE','HEB','HHSB','BelEB','KEB','EEB')
FACTORS={'PEB_total':'primaryTotal','PEB_nonrenewable':'primaryNonRenewable','PEB_renewable':'primaryRenewable','CO2eq':'co2eq_g_per_kWh'}

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def load(z,p):return json.loads(z.read(p).decode('utf-8-sig'))
def save(out,k,rows):
    with (out/('B12P_'+k+'.csv')).open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def require(cond,msg):
    if not cond: raise ValueError(msg)
def nonneg(xs):return all(math.isfinite(x) and x>=0 for x in xs)

def legal_month(d,base,sol,opt,cap):
    require(nonneg((d,base,sol,opt,cap)) and cap<=1,'invalid legal inputs')
    g=base+sol+opt; n=min(g,cap*d); k=min(base,cap*d); excess=g-n
    return dict(gross=g,net=n,komp_net=k,net_demand=d-n,komp_demand=d-k,legal_export=.8*excess,uncredited_export_discount=.2*excess,raw_surplus=excess,monthly_aggregate_direct=min(d,g),monthly_aggregate_import=max(0,d-g),monthly_aggregate_export=max(0,g-d))

def dispatch(loads,pv,capacity,p_charge,p_discharge,eta_c,eta_d,initial=0.,dt=1.):
    """Independent illustrative PV-only battery dispatch. All quantities kWh per step except kW limits.
    No grid charging, no export from battery. No assumed parameters for normative fixture.
    """
    require(len(loads)==len(pv)>0 and nonneg(loads+pv),'invalid hourly arrays')
    require(nonneg((capacity,p_charge,p_discharge,initial)) and initial<=capacity and 0<eta_c<=1 and 0<eta_d<=1 and math.isfinite(dt) and dt>0,'invalid battery')
    soc=initial; rows=[]
    for i,(l,g) in enumerate(zip(loads,pv)):
        before=soc; direct=min(l,g); surplus=g-direct; deficit=l-direct
        charge=min(surplus,p_charge*dt,max(0,capacity-soc)/eta_c)
        discharge=min(deficit,p_discharge*dt,soc*eta_d)
        soc+=eta_c*charge-discharge/eta_d
        imp=deficit-discharge; exp=surplus-charge
        loss=charge*(1-eta_c)+discharge*(1/eta_d-1)
        rows.append(dict(step=i+1,demand=l,pv=g,soc_start=before,direct=direct,charge_input=charge,discharge_output=discharge,grid_import=imp,grid_export=exp,battery_loss=loss,soc_end=soc,residual=g+imp-l-exp-loss-(soc-before)))
    return rows

def rank(mat,tol=1e-10):
    # Row normalization makes rank test independent of annual energy magnitude.
    a=[[x/max(map(abs,r)) for x in r] for r in mat if max(map(abs,r))>0]; k=0
    if not a:return 0
    for col in range(len(a[0])):
        i=max(range(k,len(a)),key=lambda i:abs(a[i][col]),default=k)
        if k==len(a) or abs(a[i][col])<tol:continue
        a[k],a[i]=a[i],a[k]; p=a[k][col];a[k]=[x/p for x in a[k]]
        for i in range(k+1,len(a)):
            p=a[i][col]; a[i]=[x-p*y for x,y in zip(a[i],a[k])]
        k+=1
        if k==len(a):break
    return k

def textpdf(p):
    raw=subprocess.check_output(['pdftotext','-layout',str(p),'-'],text=True)
    return '\n'.join(x.lstrip(' ') for x in raw.splitlines())
def blocks(s):
    t=re.split(r'^Tabelle (\d+) [—–] ',s,flags=re.M);return {int(t[i]):t[i+1] for i in range(1,len(t),2)}
def nums(s):
    return [float(x.replace(' ','').replace('\xa0','').replace(',','.')) for x in re.findall(r'(?<!\d)(?:\d{1,3}(?:[ \xa0]\d{3})+|\d+),\d{2}(?!\d)',s)]
def verify_pdfs(norms,oracle,certs,rk,reg,trans,profile):
    rows=[]
    def add(p,table,count):rows.append(dict(document=p.name,sha256=sha(p),table=table,cells=count,status='PASS'))
    p=norms/'OENORM_H_5056-2_2025_10_15_de.pdf';assert sha(p)==oracle['sourcePdfSha256'];t=textpdf(p);b=blocks(t)
    for table in range(54,58):
        ref=next(r for r in oracle['resultTables'] if r['tableNumber']==table)
        for row in ref['vectors']:
            got=nums(re.search(r'^'+str(row['fall'])+r'\s+([^\n]+)',b[table],re.M)[1]); assert got==row['monthlyHEBKWh']+[row['annualSpecificHEBKWhM2a']],(table,got)
        add(p,table,39)
    for table,power in [(51,'5,00'),(52,'5,00'),(53,'6,44')]:
        assert re.search(r'Nennleistung\s+'+power+r' kW',b[table]);assert 'unbelüftete Module' in b[table] and re.search(r'Ausrichtung\s+S 45°',b[table]);add(p,table,3)
    p=norms/'OENORM_H_5050-2_2026_11_01_de.pdf';b=blocks(textpdf(p)); corrected=[]
    for n,c in certs.items():
        for cl in ('reference','site'):
            tab=c['tables'][cl];n2=tab['tableNumber'];v=[nums(line) for line in b[n2].splitlines()];v=[x for x in v if len(x)==9];assert len(v)==4,(n2,v)
            for k,vals in zip(FACTORS,v):assert vals==[tab['rows'][k][col] for col in tab['columns']],(n2,k,vals)
            add(p,n2,36)
        cert=c['tables']['certificate'];n2=cert['tableNumber']; vals={}
        for label in ('EEBRK','EEBSK','PVEExport,SK'):
            m=re.search(r'(?<!\w)'+re.escape(label)+r'\s+(\d+,\d{2})\s+kWh/',b[n2]);assert m,(n2,label)
            v=float(m[1].replace(',','.'));old=next(x['value'] for x in cert['metrics'] if x['quantity']==label);vals[label]=v
            corrected.append(dict(table=n2,metric=label,oracle_2025=old,source_2026=v,changed=v!=old))
        add(p,n2,3)
    p=norms/'OENORM_B_8110-5_2025_10_15_de.pdf';t=textpdf(p)
    a=t.split('Tabelle A.5 — Referenzklima (Strahlungswerte auf 45° geneigte Flächen)')[-1].split('Tabelle A.6 —')[0];v=[]
    for m in re.finditer(r'^S\s+([^\n]+)',a,re.M):v+=nums(m[1]);assert len(nums(m[1]))==4
    assert v==rk;add(p,'A.5',12)
    for n in ('D.4','D.11'):
        b=t.split('Tabelle '+n+' — Region alpine Zentrallage (ZA)')[-1].split('Tabelle D.')[0]
        for k in ('a2','a1','a0'):
            l=re.search(r'^'+k+r'\s+([^\n]+)',b,re.M)[1];v=[float(x.replace('–','-').replace(',','.')) for x in re.findall(r'[–-]?\d,\d+E[+-]\d+',l)];assert v==(reg[k][:6] if n=='D.4' else reg[k][6:]),(n,k,v)
        add(p,n,18)
    b=t.split('Tabelle E.2 — Transpositionsfaktoren, Seehöhe 500 m')[-1].split('Tabelle E.3 —')[0];v=[nums(x)[0] for x in re.findall(r'^45°\s+([^\n]+)',b,re.M)];assert v==trans,(v,trans);add(p,'E.2 S45',12)
    p=norms/'OENORM_H_5056-1_2025_10_15_de.pdf';t=textpdf(p);b=blocks(t); assert nums(re.search(r'^10°\s+([^\n]+)',b[54],re.M)[1])==list(HORIZON);assert re.search(r'0,76',b[53]);add(p,54,12);add(p,53,1)
    return rows,corrected

def main():
    p=argparse.ArgumentParser();p.add_argument('source',type=Path);p.add_argument('b12d_evidence',type=Path);p.add_argument('out',type=Path);p.add_argument('--norms',type=Path,required=True);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=True)
    with zipfile.ZipFile(a.source) as z:
        assert z.testzip() is None
        rk=next(x for x in next(x for x in load(z,R+'reference-climate.json')['surfaceIrradiation'] if x['tiltDegrees']==45)['orientations'] if x['orientationGroup']=='S')['monthlyIrradiationKWhPerSquareMetre']
        reg=next(x for x in load(z,R+'global-irradiation-regression-coefficients.json')['regions'] if x['code']=='ZA');band=next(x for x in load(z,R+'transposition-factors.json')['bands'] if x['minimumExclusiveMetres']==350 and x['maximumInclusiveMetres']==750)
        trans=[next(x for x in m['tilts'] if x['tiltDegrees']==45)['factorsByAbsoluteAzimuth'][0] for m in band['months']]
        sk=[(a*750**2+b*750+c)*v for a,b,c,v in zip(reg['a2'],reg['a1'],reg['a0'],trans)]
        profile=next(x for x in load(z,R+'usage-profiles.json')['profiles'] if x['id']=='WG_1_2')
        ef=next(x for x in load(z,'validation/H5050_2_2025/oib-rl6-2025-conversion-factors.json')['rows'] if x['carrier']=='Electricity')
        oracle=load(z,'validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle.json')
        certs={n:next(x for x in load(z,'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json')['resultSets'] if x['combination']==c[-1]) for n,c in VARIANTS.items()}
    with zipfile.ZipFile(a.b12d_evidence) as z:
        assert z.testzip() is None; traces=load(z,'consolidated/service-balance-trace.json')
    checks=0;maxdelta=0.;guards=0
    def eq(x,y):
        nonlocal checks,maxdelta
        d=abs(x-y);maxdelta=max(maxdelta,d);checks+=1;assert d<=max(1e-9,1e-12*max(abs(x),abs(y))),(x,y,d)
    for args in [(-1.,1.,0.,0.,.6),(10.,1.,0.,0.,1.01),(10.,float('nan'),0.,0.,.7)]:
        try:legal_month(*args)
        except ValueError:guards+=1
        else:raise AssertionError('invalid legal state accepted')
    for args in [([1.],[1.],1.,1.,1.,0.,1.),([1.],[1.],1.,1.,1.,1.,1.,2.),([1.,2.],[1.],1.,1.,1.,1.,1.)]:
        try:dispatch(*args)
        except ValueError:guards+=1
        else:raise AssertionError('invalid physical state accepted')
    monthly=[];annual=[];compare=[];gross_bounds=[];effective=[];factor_rows=[];physical=[];physical_annual=[];upstream=[]
    for n,(base,sol,cap,_) in VARIANTS.items():
        for cl,irr in [('RK',rk),('SK',sk)]:
            record=next(x for x in traces if x['table']==n and x['semanticCase']==('REAL_REFERENCE' if cl=='RK' else 'REAL_SITE'));area=record['data']['area'];assert area==192;months=record['data']['months'];assert len(months)==12
            vec=next(x for x in next(t for t in oracle['resultTables'] if t['tableNumber']==n)['vectors'] if x['semanticCase']==record['semanticCase']);rows=[]
            for i,(m,rad) in enumerate(zip(months,irr)):
                h=m['heatingComponent'];w=m['dhwComponent'];ha=m['auxHeating'];wa=m['auxDhw'];hh=profile['internalGainsHeatingWattsPerSquareMetre']*profile['equipmentGainFraction']*area*DAYS[i]*24/1000;heb=h+w+ha+wa;eq(heb,m['heb']);d=heb+hh
                p0=rad*.76*HORIZON[i]*base;p1=rad*.76*HORIZON[i]*sol
                r=legal_month(d,p0,p1,0.,cap)
                eq(r['gross'],p0+p1);eq(r['net_demand']+r['net'],d);eq(r['gross'],r['net']+r['legal_export']+r['uncredited_export_discount']);eq(r['gross']+r['monthly_aggregate_import'],d+r['monthly_aggregate_export'])
                assert r['net']<=cap*d+1e-9 and r['komp_net']<=r['net']+1e-9
                # Explicit monthly proportional allocation per H5056 Eq217; gross service indicators are separate.
                remain=1-r['net']/d if d else 0.
                net_services=[x*remain for x in (h,w,ha,wa,hh)];eq(S(net_services),r['net_demand'])
                v=dict(table=n,climate=cl,month=i+1,source_trace_id=record['id'],plane_irradiation_kwh_m2=rad,horizon_factor=HORIZON[i],base_kwp=base,solargebot_kwp=sol,cap=cap,heating_kwh=h,dhw_kwh=w,heating_aux_kwh=ha,dhw_aux_kwh=wa,hhsb_kwh=hh,heb_kwh=heb,demand_before_pv=d,gross_komp=p0,gross_solargebot=p1,**r,net_heating=net_services[0],net_dhw=net_services[1],net_heating_aux=net_services[2],net_dhw_aux=net_services[3],net_hhsb=net_services[4]);rows.append(v);monthly.append(v)
                upstream.append(dict(table=n,climate=cl,month=i+1,archived_heb=heb,published_heb=vec['monthlyHEBKWh'][i],delta=heb-vec['monthlyHEBKWh'][i],match=abs(heb-vec['monthlyHEBKWh'][i])<=TOL))
            totals={k:S(x[k] for x in rows) for k in ('heating_kwh','dhw_kwh','heating_aux_kwh','dhw_aux_kwh','hhsb_kwh','heb_kwh','demand_before_pv','gross','gross_komp','gross_solargebot','net','komp_net','net_demand','komp_demand','legal_export','uncredited_export_discount','monthly_aggregate_direct','monthly_aggregate_import','monthly_aggregate_export')}
            eq(totals['gross'],totals['net']+totals['legal_export']+totals['uncredited_export_discount'])
            annual.append(dict(table=n,climate=cl,peak_kwp=base+sol,cap=cap,**totals,EEB=totals['net_demand']/area,PEB_annual_factor=totals['net_demand']*ef['primaryTotal']/area,PEBnr_annual_factor=totals['net_demand']*ef['primaryNonRenewable']/area,PEBr_annual_factor=totals['net_demand']*ef['primaryRenewable']/area,CO2_annual_factor=totals['net_demand']*ef['co2eq_g_per_kWh']/area/1000,PV_export_specific=totals['legal_export']/area,source_gate='MONTHLY_FACTORS_MISSING' if n==57 else 'SOLARGEBOT_GROSS_REFERENCE_CONFLICT' if n==56 else 'CONDITIONAL_UPSTREAM_AND_PARTITION'))
            tab=certs[n]['tables']['reference' if cl=='RK' else 'site']; gross_service={'HEB_TW':totals['dhw_kwh'],'HEB_TW_HE':totals['dhw_aux_kwh'],'HEB_RH':totals['heating_kwh'],'HEB_RH_HE':totals['heating_aux_kwh'],'HEB':totals['heb_kwh'],'HHSB':totals['hhsb_kwh'],'BelEB':0.,'KEB':0.,'EEB':totals['net_demand']}
            for ind,key in FACTORS.items():
                f=ef[key]/(1000 if ind=='CO2eq' else 1)
                for col in COLS:
                    pred=gross_service[col]*f/area;ref=tab['rows'][ind][col]
                    compare.append(dict(table=n,climate=cl,indicator=ind,column=col,calculated=pred,published=ref,delta=pred-ref,match=abs(pred-ref)<=TOL,policy='ANNUAL_FACTOR_FALLBACK_NOT_ADMITTED' if n==57 else 'ANNUAL_FACTORS'))
                    if n==57 and gross_service[col]>0:
                        effective.append(dict(table=n,climate=cl,indicator=ind,column=col,energy_kwh=gross_service[col],weighted_factor_lower=(ref-.005)*area/gross_service[col],weighted_factor_upper=(ref+.005)*area/gross_service[col],annual_factor=f,note='Conditional weighted interval; not monthly source rows'))
    # Reference comparisons occur after forward calculations; verify originals including corrected certificate values.
    source_rows,correction=verify_pdfs(a.norms,oracle,certs,rk,reg,trans,profile)
    cert_values={(r['table'],r['metric']):r['source_2026'] for r in correction}
    certificate=[]
    for r in annual:
        n=r['table'];cl=r['climate'];ct=certs[n]['tables']['certificate']['tableNumber']; label='EEB'+cl; exp=cert_values[(ct,'PVEExport,SK')];e=cert_values[(ct,label)]
        for metric,ref,pred in [(label,e,r['EEB'])]+([('PVEExport,SK',exp,r['PV_export_specific'])] if cl=='SK' else []):
            certificate.append(dict(table=n,climate=cl,metric=metric,calculated=pred,published_2026=ref,delta=pred-ref,match=abs(pred-ref)<=TOL))
        if cl=='SK':
            # Inverse bound independent of monthly allocation: G = D - EEB*BGF + export*BGF/0.8.
            # Does not introduce a fitted peak rating or coverage factor.
            a0=192.;d=r['demand_before_pv'];lo=d-a0*(e+.005)+a0*(exp-.005)/.8;hi=d-a0*(e-.005)+a0*(exp+.005)/.8
            gross_bounds.append(dict(table=n,climate=cl,pre_pv_demand_kwh=d,declared_peak_kwp=r['peak_kwp'],computed_gross_kwh=r['gross'],required_gross_lower_kwh=lo,required_gross_upper_kwh=hi,minimum_outside_gap_kwh=max(0,lo-r['gross'],r['gross']-hi),implied_peak_lower_kwp=lo/(r['gross']/r['peak_kwp']),implied_peak_upper_kwp=hi/(r['gross']/r['peak_kwp']),compatible=lo<=r['gross']<=hi))
    # T57 factors: an upper bound on rank of all independent weighted observations, including EEB.
    weights=[]
    for cl in ('RK','SK'):
        m=[x for x in monthly if x['table']==57 and x['climate']==cl]
        for k in ('heating_kwh','dhw_kwh','heating_aux_kwh','dhw_aux_kwh','hhsb_kwh','net_demand'):
            weights.append([x[k]/192 for x in m]);factor_rows.append(dict(climate=cl,quantity=k,**{f'm{i+1:02d}':x[k]/192 for i,x in enumerate(m)}))
    rr=rank(weights);assert rr<12
    # Physical battery identifiability negative control: equal aggregate demand/generation, different hourly coincidence.
    for name,l,g,c,pw,eta in [('coincident_no_battery',[0.,5.,0.,5.],[0.,5.,0.,5.],0.,0.,1.),('shifted_no_battery',[0.,0.,5.,5.],[5.,5.,0.,0.],0.,0.,1.),('shifted_5kWh',[0.,0.,5.,5.],[5.,5.,0.,0.],5.,5.,.9),('shifted_10kWh',[0.,0.,5.,5.],[5.,5.,0.,0.],10.,5.,.9),('shifted_10kWh_2kW',[0.,0.,5.,5.],[5.,5.,0.,0.],10.,2.,.9)]:
        rows=dispatch(l,g,c,pw,pw,eta,eta)
        for r in rows:
            eq(r['residual'],0.);assert -1e-10<=r['soc_end']<=c+1e-10;assert not (r['charge_input']>0 and r['discharge_output']>0)
            physical.append(dict(fixture=name,capacity=c,power_limit=pw,eta_charge=eta,eta_discharge=eta,**r))
        sums={k:S(x[k] for x in rows) for k in ('demand','pv','direct','charge_input','discharge_output','grid_import','grid_export','battery_loss')};ds=rows[-1]['soc_end']-rows[0]['soc_start'];eq(sums['pv']+sums['grid_import'],sums['demand']+sums['grid_export']+sums['battery_loss']+ds)
        physical_annual.append(dict(fixture=name,capacity=c,power_limit=pw,eta_charge=eta,eta_discharge=eta,**sums,soc_change=ds))
    # One-period mixed-carrier discriminator for June 2026 OIB FAQ; intra-tier allocation is not generalized.
    # Separate compensation credit from optimization; no double counting of actual electricity.
    priority=[]
    for policy in ('proportional','faq_compensation_first'):
        demand={'gas_heat':60.,'electric_aux':10.,'electric_household':30.};credit=40.;limit=80.;komp=min(credit,max(0,S(demand.values())-limit));rem=credit-komp
        if policy=='proportional': reductions={k:credit*v/S(demand.values()) for k,v in demand.items()}
        else:
            # Heating-tier includes 60 gas heat + 10 electric heating auxiliary; proportional within that tier is a declared diagnostic choice.
            reductions={'gas_heat':komp*60/70,'electric_aux':komp*10/70,'electric_household':0.};avail=40-reductions['electric_aux'];x=min(rem,avail);reductions['electric_aux']+=x*(10-reductions['electric_aux'])/avail;reductions['electric_household']+=x*30/avail;reductions['gas_heat']+=rem-x
        eq(S(reductions.values()),credit);gas=demand['gas_heat']-reductions['gas_heat'];elec=40-reductions['electric_aux']-reductions['electric_household'];eq(gas+elec,60.)
        priority.append(dict(policy=policy,demand_before=100.,legal_credit=credit,conditional_compensation_needed=komp,gas_remaining=gas,electricity_remaining=elec,EEB=gas+elec,PEB=gas*1.1+elec*1.43,physical_credit_not_posted=True))
    for k,rows in [('MONTHLY',monthly),('ANNUAL',annual),('HEB_UPSTREAM',upstream),('H5050_INDICATORS',compare),('CERTIFICATE',certificate),('GROSS_FEASIBILITY',gross_bounds),('MONTHLY_FACTOR_EFFECTIVE',effective),('MONTHLY_FACTOR_WEIGHTS',factor_rows),('BATTERY_STEPS',physical),('BATTERY_SUMMARY',physical_annual),('OIB_PRIORITY',priority),('SOURCE_VERIFICATION',source_rows),('CERTIFICATE_CORRECTION',correction)]:save(a.out,k,rows)
    assert len(monthly)==96 and all(x['match'] for x in upstream)
    ordinary=[x for x in compare if x['table'] in (54,55)];ordcert=[x for x in certificate if x['table'] in (54,55)];assert all(x['match'] for x in ordinary) and all(x['match'] for x in ordcert),[(x) for x in ordinary+ordcert if not x['match']]
    assert [r['compatible'] for r in gross_bounds]==[True,True,False,False]
    summary=dict(stage='B12P',status='CONDITIONAL_NUMERIC_AGREEMENT_SOURCE_HOLD',source_sha256=sha(a.source),parent_b12d_evidence_sha256=sha(a.b12d_evidence),original_pdf_cells_verified=sum(r['cells'] for r in source_rows),archived_monthly_HEB_matches=sum(x['match'] for x in upstream),distinct_vectors=len(annual),monthly_states=len(monthly),arithmetic_checks=checks,guard_checks=guards,max_arithmetic_delta=maxdelta,ordinary_indicator_matches=sum(x['match'] for x in ordinary),ordinary_indicator_count=len(ordinary),ordinary_certificate_matches=sum(x['match'] for x in ordcert),ordinary_certificate_count=len(ordcert),monthly_factor_weight_matrix_rank=rr,monthly_factor_unknowns_per_independent_factor=12,monthly_factor_nullity_at_least=12-rr,physical_synthetic_fixtures=len(physical_annual),physical_synthetic_steps=len(physical),corrected_certificate_values=[x for x in correction if x['changed']],independent_audit_executes_dotnet=False,production_changes=False,strict_admission=0,source_gates=['SOLARGEBOT_GROSS_REFERENCE_CONFLICT','MONTHLY_CONVERSION_ROWS_UNAVAILABLE','BATTERY_CAPACITY_EFFICIENCY_DISPATCH_UNSPECIFIED','COMPENSATION_OPTIMIZATION_PARTITION_UNRESOLVED','UPSTREAM_HEB_SOURCE_GATES_INHERITED'])
    (a.out/'B12P_SUMMARY.json').write_text(json.dumps(summary,indent=2,ensure_ascii=False)+'\n');print(json.dumps(summary,indent=2,ensure_ascii=False))
if __name__=='__main__':main()
