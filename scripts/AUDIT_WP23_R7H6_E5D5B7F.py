#!/usr/bin/env python3
"""Independent decimal DHW component audit. Inverse intervals are evidence ONLY.
No solver/oracle import or reference-derived parameters in forward_dhw().
The selected 2025 fixture interpretation uses historical pipe era and 55 C fallback.
"""
import argparse,csv,hashlib,json,re,subprocess
from decimal import Decimal as D, getcontext
from pathlib import Path
getcontext().prec=42
TOL=D('.005'); DAYS=[31,28,31,30,31,30,31,31,30,31,30,31]
TABLES=(7,22,28)

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def readpdf(p):return subprocess.check_output(['pdftotext','-layout',str(p),'-'],text=True)
def decimal(x):return D(str(x))
def write(path,rows):
    with path.open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def readcsv(path):return list(csv.DictReader(path.open()))
def nums(s):return [D(x.replace(' ','').replace(',','.')) for x in re.findall(r'\d{1,3}(?: \d{3})+,\d{2}|\d+,\d{2}',s)]

def source_targets(pdf,year):
    text=readpdf(pdf);marks=list(re.finditer(r'(?m)^\s*Tabelle (\d+)\s*[—–-]\s*([^\n]+)',text)); result={}
    mapping={t:t+(year==2019 and t>21) for t in TABLES}
    for i,m in enumerate(marks):
        if 'Ergebnisse' not in m[2] or int(m[1]) not in mapping.values():continue
        table=next(k for k,v in mapping.items() if v==int(m[1]));block=text[m.end():marks[i+1].start() if i+1<len(marks) else len(text)]
        for line in block.splitlines():
            rr=re.match(r'^([1-4])\s{2,}',line.strip())
            if not rr:continue
            v=nums(line.strip()[rr.end():]);f=int(rr[1])
            if f not in (1,3 if year==2025 else 4):continue
            assert len(v)==13,(year,table,f,v)
            result[table,f!=1]=(v,text.count('\f',0,m.start())+1)
    assert len(result)==6
    return result

def profiles(pdf,year):
    s=readpdf(pdf); n=' '.join(s.split());
    if year==2019:
        assert re.search(r'Nutzungseinheiten\s+–\s+2,6875\s+–\s+0,41\s+0,59\s+21',n)
        assert len(re.findall(r'einheiten\s+–\s+4,0625\s+–\s+0,36\s+0,64\s+28',n))==2
        assert '2019 03 15' in n
    else:
        assert re.search(r'Nutzungseinheiten\s+–\s+2,687 5\s+–\s+0,41\s+0,59\s+21',n)
        assert len(re.findall(r'einheiten\s+–\s+4,062 5\s+–\s+0,36\s+0,64\s+28',n))==2
    # Table A.1: extract all 12 reference climate temperatures. Table B.4: lower altitude regression.
    a=s[s.index('Tabelle A.1 — Referenzklima (Temperatur- und Strahlungswerte auf ebene Flächen)'):]
    a=a[:a.index('Tabelle A.2 —')]; rk=[]
    for line in a.splitlines():
        if line.strip().startswith('Temperatur') and '°C' in line:
            rk.extend(D(x.replace(',','.')) for x in re.findall(r'([-−–]?\d+,\d+)\s*°C',line.replace('−','-').replace('–','-')))
    b=s[s.index('Tabelle B.4 — Region alpine Zentrallage (ZA)'):];b=b[:b.index('Tabelle B.5 —')]
    ab=[]
    for line in b.splitlines():
        if re.match(r'^\s*[ab]\s+[−–-]?\d+,\d+',line):
            ab.append([D(x.replace(',','.')) for x in re.findall(r'[-]?\d+,\d+',line.replace('−','-').replace('–','-'))]);
            if len(ab)==2:break
    assert len(rk)==12 and len(ab)==2 and all(len(x)==12 for x in ab),(year,rk,ab)
    sk=[a+b*D('7.5') for a,b in zip(*ab)]
    return {False:rk,True:sk},(21,28)

def forward_dhw(table,days,te,rate,pipe_u=D('.24'),rounded_area=False,rounded_site_temperature=False):
    """H5056-1 Eq1,8,28-34,38,44,121,226,229,230; tables 4,5,7-11.
    Historical source fallback 55 C from 2019/2024 Table 8; 2025 fixture has no tank.
    Independent thermal and electrical component calculation; no reference target here.
    """
    efh=table==7; bgf=D(192) if efh else D('91.39')*D('10.74')*3
    if rounded_area:bgf=bgf.quantize(D('.01'))
    bf=bgf*D('.8'); days=D(days); hours=24*days
    if rounded_site_temperature:te=te.quantize(D('.01'))
    theta=D(55) if efh else 23+37*(1-(-bf/1550).exp()); ambient=D(20) if efh else (20+te)/2
    useful=D(rate)*bgf*days/1000; emission=D('.083')*bf*hours/1000
    l_dist=7+D('.013')*bf;l_riser=D('.05')*bf
    l_cdist=6+D('.013')*bf if efh else D(0);l_criser=D('.05')*bf if efh else D(0)
    kd=pipe_u*(l_dist+l_cdist)*D('1.7'); kr=pipe_u*(l_riser+l_criser)*D('1.35');k=kd+kr
    qd=kd*(theta-ambient)*hours/1000;qr=kr*(theta-ambient)*hours/1000
    branch=D('.2')*bf*D('2.42')*hours/1000
    circ=D('.001')*(27+D('.011')*bf)*hours if efh else D(0)
    p=D(rate)*bf*6/1000;pump_power=D('.005')*(44+D('.076')*bf)
    runtime= D('2.5')*useful/p; exchanger=pump_power*runtime
    recovery=D('.5')*(circ+exchanger);req=useful+emission+qd+qr+branch-recovery
    gen=D('.02')*req;heb=req+gen+circ+exchanger
    return dict(bgf=bgf,bf=bf,days=days,te=te,rate=rate,theta=theta,ambient=ambient,pipe_u=pipe_u,l_dist=l_dist,l_riser=l_riser,l_cdist=l_cdist,l_criser=l_criser,k_dist=kd,k_riser=kr,k_pipe=k,useful=useful,emission=emission,dist_loss=qd,riser_loss=qr,branch=branch,circ=circ,nominal=p,pump_power=pump_power,runtime=runtime,exchanger=exchanger,recovery=recovery,required=req,gen=gen,heb=heb,ambientSlope= -D('1.02')*k*D('.5')*24/1000 if not efh else D(0))

def interval(rows,sens):
    """Intersection of necessary one-parameter delta ranges. No parameter used for prediction."""
    lo=None;hi=None; no_effect=0
    for r in rows:
        x=decimal(sens(r));e=decimal(r['residual'])
        if not x:
            if abs(e)>TOL:no_effect+=1
            continue
        a,b=sorted(((-TOL-e)/x,(TOL-e)/x));lo=a if lo is None else max(lo,a);hi=b if hi is None else min(hi,b)
    return dict(lower=lo,upper=hi,feasible=not no_effect and (lo is None or lo<=hi),zeroSensitivityConflicts=no_effect)

def affine_bounds(rows):
    """For residual/day = a + b*Te, intersect all rounding strips exactly in Decimal.
    Pairwise strip inequalities yield necessary and sufficient interval for b.
    No chosen intercept/slope is evaluated as an admitted model.
    """
    v=[(decimal(x['te']),(decimal(x['residual'])-TOL)/decimal(x['days']),(decimal(x['residual'])+TOL)/decimal(x['days'])) for x in rows]
    lo=None;hi=None;empty=False
    for t,l,_ in v:
        for u,_,h in v:
            k=u-t
            if k>0:val=(h-l)/k;hi=val if hi is None else min(hi,val)
            elif k<0:val=(h-l)/k;lo=val if lo is None else max(lo,val)
            elif l>h:empty=True
    ok=not empty and (lo is None or hi is None or lo<=hi)
    # Intercept bounds from piecewise-linear envelopes: extrema occur at endpoints or pairwise crossings.
    alo=ahi=None
    if ok and lo is not None and hi is not None:
        candidates={lo,hi}
        for t,l,h in v:
            for u,ll,hh in v:
                if t==u:continue
                for s in ((l-ll)/(t-u),(h-hh)/(t-u)):
                    if lo<=s<=hi:candidates.add(s)
        limits=[(max(l-s*t for t,l,h in v),min(h-s*t for t,l,h in v)) for s in candidates]
        alo=min(x[0] for x in limits);ahi=max(x[1] for x in limits)
    return dict(slopeLower=lo,slopeUpper=hi,interceptLower=alo,interceptUpper=ahi,feasible=ok)

def main():
    p=argparse.ArgumentParser();p.add_argument('out',type=Path);p.add_argument('sources',type=Path);p.add_argument('fresh',type=Path);p.add_argument('parent',type=Path);a=p.parse_args();o=a.out;o.mkdir(parents=True,exist_ok=True)
    source={};manifest=[];targets={};climates={}
    for year in (2019,2024,2025):
        for part in (1,2):
            q,=a.sources.glob(f'*5056-{part}_{year}_*.pdf');source[year,part]=q;manifest.append(dict(file=q.name,sha256=sha(q),role='Methodology' if part==1 else 'Reference results'))
        targets[year]=source_targets(source[year,2],year)
    for year in (2019,2025):
        q,=a.sources.glob(f'*B_8110-5_{year}_*.pdf');climates[year],_=profiles(q,year);manifest.append(dict(file=q.name,sha256=sha(q),role='January historical proxy' if year==2019 else 'Current profile and climate'))
    assert climates[2019]==climates[2025]
    climate_rows=[dict(climate='SK' if site else 'RK',month=i+1,tempJanuary2019=x,tempOctober2025=y,delta=x-y) for site in (False,True) for i,(x,y) in enumerate(zip(climates[2019][site],climates[2025][site]))]
    write(o/'source_manifest.csv',manifest);write(o/'climate_lineage.csv',climate_rows)
    F=a.fresh;P=a.parent
    for mode in ('default','exact-full','exact-fraction'):
        for name in ('H5056_2_MONTHLY_1356.csv','service-balance-trace.json'):
            assert (F/mode/name).read_bytes()==(P/mode/name).read_bytes(),(mode,name)
    compiled={x['id']:x['data'] for x in json.loads((F/'exact-full/service-balance-trace.json').read_text())}
    fr=readcsv(F/'monthly_comparison.csv');annual=[r for r in fr if r['mode']=='exact-full']
    rows=[];diff=[];rounding=[];aux_checks=0
    for rr in annual:
        table=int(rr['case'].split('-')[0][1:]);site=rr['case'].endswith('SITE');m=int(rr['month']);target=targets[2025][table,site][0][m-1];assert target==decimal(rr['reference']);aux_checks+=1
        if rr['active']=='True':continue
        v=forward_dhw(table,DAYS[m-1],climates[2025][site][m-1],21 if table==7 else 28);c=compiled[rr['case']]['months'][m-1];assert c['balance']['requiredHeating']==0
        vals={'useful':c['balance']['usefulDhw'],'emission':c['dhwEmission'],'pipes':c['conditionedDhwDistribution']+c['unconditionedDhwDistribution'],'branch':c['dhwBranch'],'circ':c['dhwDistributionAux'],'exchanger':c['dhwExchangerAux'],'recovery':c['auxiliary']['dhwDistributionRecoveryCreditKilowattHours']+c['auxiliary']['dhwHeatExchangerRecoveryCreditKilowattHours'],'required':c['balance']['requiredDhw'],'gen':c['dhwGeneration'],'nominal':c['generation']['dhwNominalPowerPerSystemKilowatts'],'heb':c['heb']}
        for name,value in vals.items():
            independent=v['dist_loss']+v['riser_loss'] if name=='pipes' else v[name];delta=independent-decimal(value);assert abs(delta)<D('1e-8');diff.append(dict(case=rr['case'],month=m,component=name,independent=independent,compiled=value,delta=delta))
        assert v['runtime']==D('2.5')*v['bgf']/v['bf']*v['days']/6
        assert abs(v['heb']-(D('1.02')*(v['useful']+v['emission']+v['dist_loss']+v['riser_loss']+v['branch'])+D('.49')*(v['circ']+v['exchanger'])))<D('1e-36');aux_checks+=2
        residual=v['heb']-target;rows.append(dict(case=rr['case'],month=m,**v,target=target,residual=residual,dailyResidual=residual/v['days'],sourceAdmission=False))
        for name,kwargs in [('printed_BGF',dict(rounded_area=True)),('rounded_outdoor_0.01K',dict(rounded_site_temperature=True)),('both_rounded',dict(rounded_area=True,rounded_site_temperature=True))]:
            alt=forward_dhw(table,DAYS[m-1],climates[2025][site][m-1],21 if table==7 else 28,**kwargs);rounding.append(dict(case=rr['case'],month=m,alternative=name,deltaFromExact=alt['heb']-v['heb'],residual=alt['heb']-target,pass_month=abs(alt['heb']-target)<=TOL))
    assert len(rows)==18 and len(diff)==198
    write(o/'component_receipts.csv',rows);write(o/'compiled_component_differential.csv',diff);write(o/'input_rounding_controls.csv',rounding)
    # Test each component separately for feasibility of a SINGLE unknown adjustment over the summer set.
    candidates={
      'useful_or_profile_scale':lambda r:D('1.02')*r['useful'],
      'emission_scale':lambda r:D('1.02')*r['emission'],
      'distribution_scale':lambda r:D('1.02')*r['dist_loss'],
      'riser_scale':lambda r:D('1.02')*r['riser_loss'],
      'all_pipe_loss_scale':lambda r:D('1.02')*(r['dist_loss']+r['riser_loss']),
      'branch_loss_scale':lambda r:D('1.02')*r['branch'],
      'circ_aux_scale':lambda r:D('.49')*r['circ'],
      'exchanger_aux_scale':lambda r:D('.49')*r['exchanger'],
      'all_aux_scale':lambda r:D('.49')*(r['circ']+r['exchanger']),
      'recovery_fraction_absolute_delta':lambda r:-D('1.02')*(r['circ']+r['exchanger']),
      'secondary_loss_fraction_absolute_delta':lambda r:r['required'],
      'pipe_temperature_offset_K':lambda r:D('1.02')*r['k_pipe']*24*r['days']/1000,
      'unconditioned_ambient_offset_K':lambda r:-D('1.02')*r['k_pipe']*24*r['days']/1000 if r['case'].startswith(('T22-','T28-')) else D(0),
      'ambient_weight_absolute_delta':lambda r:-D('1.02')*r['k_pipe']*24*r['days']/1000*(r['te']-20) if r['case'].startswith(('T22-','T28-')) else D(0),
    }
    interval_rows=[];affine=[]
    def group(z,g):return z if g=='ALL' else [r for r in z if (r['case'].startswith('T7-') if g=='EFH' else not r['case'].startswith('T7-'))]
    for g in ('EFH','MFH','ALL'):
        subset=group(rows,g)
        for name,sens in candidates.items():interval_rows.append(dict(group=g,component=name,cells=len(subset),**interval(subset,sens),diagnosticOnly=True))
        for scope,rr in [('summer',subset),('full_active_month',group(annual,g)),('fractional_full_year',group([r for r in fr if r['mode']=='exact-fraction'],g))]:
            single=interval(rr,lambda r:-decimal(r['days']));ab=affine_bounds(rr)
            affine.append(dict(group=g,scope=scope,cells=len(rr),dailyOffsetLower=single['lower'],dailyOffsetUpper=single['upper'],dailyOffsetFeasible=single['feasible'],**ab,diagnosticOnly=True))
    assert next(x for x in affine if x['group']=='EFH' and x['scope']=='full_active_month')['dailyOffsetFeasible']
    assert not next(x for x in affine if x['group']=='MFH' and x['scope']=='summer')['dailyOffsetFeasible']
    assert next(x for x in affine if x['group']=='MFH' and x['scope']=='full_active_month')['feasible']
    write(o/'component_identifiability.csv',interval_rows);write(o/'residual_interval_geometry.csv',affine)
    # Historical matched DHW-only candidates: explicitly conditional on absent heating in older cases.
    # Reconstruct only source-supported common components, not complete historical system scenarios.
    selected={(7,False):[6,7,8],(7,True):[7],(22,False):[7],(28,False):[5,6,7,8,9],(28,True):[6,7,8]}
    hist=[]
    for (table,site),months in selected.items():
        for m in months:
            v=forward_dhw(table,DAYS[m-1],climates[2019][site][m-1],21 if table==7 else 28)
            now=targets[2025][table,site][0][m-1]
            for year in (2019,2024,2025):
                target=targets[year][table,site][0][m-1];res=v['heb']-target
                # inverse only: rate adjustment, with Eq44 co-sizing, cancels runtime rate dependence.
                slope=D('1.02')*v['bgf']*v['days']/1000
                rate_lower=D(v['rate'])+(-TOL-res)/slope;rate_upper=D(v['rate'])+(TOL-res)/slope
                hist.append(dict(edition=year,table2025=table,climate='SK' if site else 'RK',month=m,days=v['days'],te=v['te'],rateUsed=v['rate'],calculated=v['heb'],reference=target,residual=res,currentMinusHistorical=now-target,deltaPerDay=(now-target)/v['days'],impliedRateLower_DIAGNOSTIC_ONLY=rate_lower,impliedRateUpper_DIAGNOSTIC_ONLY=rate_upper,profileStatus='Verified current' if year==2025 else 'January 2019 proxy; applicable edition not established',sourceAdmission=False))
    assert len(hist)==39
    write(o/'historical_component_replay.csv',hist)
    summary=dict(currentSummerCells=len(rows),compiledComponentChecks=len(diff),maxComponentDifference=str(max(abs(x['delta']) for x in diff)),upstreamClimateIdentical=24,historicalConditionalCells=len(hist),identityAndTargetChecks=aux_checks,oneParameterTests=len(interval_rows),affineTests=len(affine),fullYearForwardCells=len(annual),completeReferenceVectors=0,sourceAdmission=False,productionPolicyChanged=False,missingHistoricalProfiles=['B8110-5 successor after 2019-01-15','B8110-5 applicable in March 2024'],canonicalParentReceiptsByteIdentical=6)
    (o/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
