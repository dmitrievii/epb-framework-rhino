#!/usr/bin/env python3
"""Independent B12Z native reporting and topology audit, no reference targets passed to C#.
Usage: runs baseline_B12Y_runs original_pdf_dir output_dir
"""
import calendar,csv,hashlib,json,math,re,subprocess,sys
from pathlib import Path
runs,baseline,sources,out=map(Path,sys.argv[1:]);out.mkdir(parents=True,exist_ok=True)
M=[calendar.month_name[i].lower() for i in range(1,13)]
T={25:(34,35),30:(49,50),36:(67,68)}
COMP=('dhw_heat','dhw_aux','rh_heat','rh_aux_including_fan');MET=('PEB','PEBnr','PEBr','CO2')
F=((1.19,1.43,1.19,1.43),(.80,.43,.80,.43),(.39,1.,.39,1.),(.118,.074,.118,.074))
MODES=('printed','central-store','central-exchanger','central-all','z-central-store-rating','z-central-hx-rating','z-central-both-rating','x-fan-reference')
counts={};monthly=[];annual=[];carrier=[];regression=[];capacity=[];bounds=[];differential=[];source=[]
def check(k,b,context=None):
    if not b: raise AssertionError((k,context))
    counts[k]=counts.get(k,0)+1
def eq(k,a,b,tol=1e-7):check(k,math.isclose(a,b,abs_tol=tol,rel_tol=1e-12),(a,b))
def v(o,k,i):return o[k][M[i]]
def dump(name,rows):
    with (out/name).open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def pages(fn):return subprocess.check_output(['pdftotext','-layout',str(sources/fn),'-'],text=True).split('\f')
def tables(fn):
    pg=pages(fn);result={}
    for t in (34,35,49,50,67,68):
        pat=rf'Tabelle {t}\s+—\s+Ergebnisse';matches=[(i,p) for i,p in enumerate(pg,1) if re.search(pat,p)];check('unique published table',len(matches)==1,t)
        n,text=matches[0];block=re.split(pat,text,maxsplit=1)[1];block=re.split(r'(?:Tabelle \d+\s+—\s+Ergebnisse|Spezifische Werte|In Analogie)',block,maxsplit=1)[0]
        vals=[re.findall(r'\d+,\d{2}',l) for l in block.splitlines()];rows=[[float(x.replace(',','.')) for x in v] for v in vals if len(v)==9];check('four source rows',len(rows)==4,t);result[t]=(n,rows)
    return result
refs={2025:tables('OENORM_H_5050-2_2025_10_15_de.pdf'),2026:tables('OENORM_H_5050-2_2026_11_01_de.pdf')}
for t in refs[2025]:
    for j in range(4):
        for k in range(9):
            eq('original edition equality',refs[2025][t][1][j][k],refs[2026][t][1][j][k],1e-12)
            for year in refs:source.append(dict(edition=year,table=t,page=refs[year][t][0],metric=MET[j],column=(*COMP,'HEB','HHSB','BelEB','KEB','EEB')[k],value=refs[year][t][1][j][k]))
# Direct original equipment-table source checks. Rendered p29/31 inspected separately.
p=pages('OENORM_H_5056-2_2025_10_15_de.pdf')
for page,circ,temp in ((29,'ohne Zirkulation','60 °C/35 °C'),(31,'mit Zirkulation','55 °C/45 °C')):
    text=' '.join(p[page-1].split());
    for term in (circ,temp,'keine Wärmebereitstellung','indirekt, fernwärmebeheizter Warmwasser-','36','81,79 m2','3/3 gedämmt','kein Speicher'):
        check('source equipment cell',term in text,(page,term))
# Source text of charging formula + exclusions; not evidence of physical pump count.
p1=pages('OENORM_H_5056-1_2025_10_15_de.pdf')
for page,terms in ((81,('0,001','0,005','44 + 0,076','(228)','(230)')),(83,('Nah-/Fernwärme','Hilfsenergieeinsatz nicht zu berücksichtigen')),(104,('mittlere Teilfläche','Multiplikation mit der Anzahl der Wohneinheiten'))):
    for term in terms:check('original equation or Annex D source',term in ' '.join(p1[page-1].split()),(page,term))
for mode in ('printed','central-store','central-exchanger','x-fan-reference'):
    for name in ('H5056_2_MONTHLY_1356.csv','H5056_2_FINAL_RECERTIFICATION_113.csv'):
        a=runs/mode/name;b=baseline/mode/name;check('parent baseline CSV equality',a.read_bytes()==b.read_bytes(),(mode,name));regression.append(dict(mode=mode,file=name,rows=len(list(csv.DictReader(a.open()))),byte_identical=True))
capacity_groups={}
for mode in MODES:
    traces=[x for x in json.loads((runs/mode/'service-balance-trace.json').read_text()) if x['table'] in T];check('targeted vectors present',len(traces)==(2 if mode=='x-fan-reference' else 6),mode)
    targets={(x['id'],int(x['month'])):float(x['expected_heb_kwh']) for x in csv.DictReader((runs/mode/'H5056_2_MONTHLY_1356.csv').open())}
    for x in traces:
        ident=x['id'];t=x['table'];d=x['data'];z=d['zone'];a=z['auxiliaryEnergy'];l=z['dhwLosses'];r=d['b12Z'];area=d['area'];ht=T[t][int('SITE' in ident)];check('statutory admission false',r['statutoryAdmission']==False and d['statutoryAdmission']==False)
        n=l['systemUnitCount'];bf=l['totalReferenceFloorAreaSquareMetres'];p=.1*(bf/n*.028/.036)**.7;P=p*n;Pc=.1*(bf*.028/.036)**.7
        eq('nonlinear aggregate rating',Pc,P*n**(-.3));s=r['service'];check('canonical four service rows',[e['name'] for e in s]==list(COMP));native=r['native'];check('distinct native component paths',len({q['sourceComponentPath'] for q in native})==len(native))
        local=[];cs=[]
        for i in range(12):
            day=calendar.monthrange(2025,i+1)[1];H=24*day;gm=z['heatingGeneration']['months'][i];q=v(z,'usefulDhwHeatDemandKilowattHours',i);fan=v(z['ledger'],'ventilationFanAuxiliaryElectricity',i)
            vals=[e['energy'][i] for e in s];eq('DHW heat native to H5056',vals[0],gm['requiredDhwKilowattHours']+gm['dhwGenerationLossKilowattHours']);eq('RH heat native to H5056',vals[2],gm['requiredHeatingKilowattHours']+gm['heatingGenerationLossKilowattHours']);eq('DHW aux native to H5056',vals[1],v(z['ledger'],'auxiliaryEnergyDhw',i));eq('RH aux native to H5056',vals[3],v(z['ledger'],'auxiliaryEnergyHeating',i));eq('fan once',fan,sum(e['energy'][i] for e in native if e['owner']=='VENTILATION'))
            eq('native component conservation',sum(e['energy'][i] for e in native),vals[1]+vals[3]);eq('HEB conservation',sum(vals),v(z,'heatingEnergyDemandKilowattHours',i));eq('isolated scenario EEB=HEB',sum(vals),r['scenario']['eeb'][i]);
            for j,metric in enumerate(MET):
                k={"PEB":"peb","PEBnr":"peBnr","PEBr":"peBr","CO2":"cO2"}[metric];
                for c in range(4):eq('independent source conversion',s[c][k][i],vals[c]*F[j][c]);
                eq('native scenario conversion conservation',sum(e[k][i] for e in s),r['scenario'][k][i]);
            wv=v(a,'dhwDistributionAuxiliary',i);ws=v(a,'dhwStorageAuxiliary',i);wt=v(a,'dhwHeatExchangerAuxiliary',i);eq('Eq38 credit conservation',gm['requiredDhwKilowattHours'],q+v(l,'emissionLosses',i)+v(l,'distributionLosses',i)+v(l,'storageLosses',i)-.5*(wv+wt));
            if mode.startswith('z-central-'):
                h=2.5*q/Pc;ws0=.001*(44+.076*bf)*h if mode in ('z-central-store-rating','z-central-both-rating') else 0;wt0=.005*(44+.076*bf)*h if mode in ('z-central-hx-rating','z-central-both-rating') else 0
                eq('central Eq227/228 recalculated whole-area rating',ws,ws0);eq('central Eq229/230 recalculated whole-area rating',wt,wt0);eq('local circulation unchanged',wv,n*.001*(27+.011*bf/n)*H if t!=25 else 0)
            heb=sum(vals);target=targets[ident,i+1];row=dict(mode=mode,id=ident,month=i+1,**dict(zip(COMP,vals)),circulation=wv,storage_aux=ws,exchanger_aux=wt,required_dhw=gm['requiredDhwKilowattHours'],distribution_loss=v(l,'distributionLosses',i),storage_loss=v(l,'storageLosses',i),heb=heb,target=target,delta=heb-target);monthly.append(row);local.append(row)
            if t!=25 and mode in ('printed','z-central-store-rating','central-exchanger'):
                tp=l['twoPipe'];L=v(tp,'fullTimeConditionedSharedLosses',i)+v(tp,'fullTimeUnconditionedSharedLosses',i);r0=tp['runtimeFractions'][i];base=gm['requiredDhwKilowattHours']-r0*L;qh=v(z,'usefulSpaceHeatingDemandKilowattHours',i);rhs=qh+base;eq('printed fixed point independent',r0,rhs/(P*H-L));den=Pc*H-L;rw=rhs/den if den>0 else None;minp=(rhs+L)/H
                cap=dict(mode=mode,id=ident,month=i+1,hours=H,local_rating_sum=P,whole_area_rating=Pc,full_shared_loss=L,base_dhw_heat=base,heating_qh=qh,rhs=rhs,printed_runtime_fraction=r0,whole_area_runtime_fraction=rw,whole_area_feasible=rw is not None and 0<=rw<=1,min_feasible_rating=minp,existing_aux=vals[1],existing_standby=gm['tertiaryHeatExchangerLossKilowattHours'],published_heb=target);capacity.append(cap);cs.append(cap)
        totals=[sum(e['energy']) for e in s];limits=[]
        for c,actual in enumerate(totals):
            ref=refs[2026][ht][1];lo=max(0,max((ref[j][c]-.005)*area/F[j][c] for j in range(4)));hi=min((ref[j][c]+.005)*area/F[j][c] for j in range(4));check('nonempty annual carrier interval',lo<=hi,(ident,c));limits.append((lo,hi));carrier.append(dict(mode=mode,id=ident,h5050_table=ht,component=COMP[c],actual=actual,reference_low=lo,reference_high=hi,interval_pass=lo<=actual<=hi,delta_to_midpoint=actual-(lo+hi)/2))
        total=sum(totals);target=sum(q['target'] for q in local);eq('annual HEB service sum',total,sum(q['heb'] for q in local));check('original H5056/H5050 intervals overlap',sum(q[0] for q in limits)<=target+.06 and sum(q[1] for q in limits)>=target-.06)
        annual.append(dict(mode=mode,id=ident,area=area,heb=total,target=target,specific=total/area,rmse=math.sqrt(sum(q['delta']**2 for q in local)/12),months_matched=sum(abs(q['delta'])<=.011 for q in local),carrier_intervals_matched=sum(lo<=actual<=hi for actual,(lo,hi) in zip(totals,limits)),**dict(zip(COMP,totals))))
        if cs:capacity_groups[(mode,ident)]=cs
# Constant shared rating feasibility under fixed Qh, base DHW load, geometry, auxiliary and existing standby.
# Retaining all standby heat in DHW makes this a generous upper bound, not an actual equipment alternative.
for (mode,ident),cs in capacity_groups.items():
    minp=max(c['min_feasible_rating'] for c in cs);common=max(c['min_feasible_rating'] for (md,_),cc in capacity_groups.items() if md==mode for c in cc)
    def summer_upper(P):
        total=0
        for c in cs[5:8]:
            L=c['full_shared_loss'];r=c['rhs']/(P*c['hours']-L);check('bound feasible runtime',0<=r<=1+1e-10,(mode,ident,r));check('summer base heating zero',abs(c['heating_qh'])<1e-7)
            total+=1.02*(c['base_dhw_heat']+r*L)+c['existing_standby']+c['existing_aux']
        return total
    ref=sum(c['published_heb'] for c in cs[5:8]);b=summer_upper(minp);bc=summer_upper(common)
    bounds.append(dict(mode=mode,id=ident,whole_area_rating=cs[0]['whole_area_rating'],whole_area_infeasible_months=sum(not c['whole_area_feasible'] for c in cs),max_whole_area_runtime=max(c['whole_area_runtime_fraction'] for c in cs),min_case_rating=minp,min_common_rating=common,summer_upper_case_rating=b,summer_upper_common_rating=bc,summer_published=ref,summer_gap_common=ref-bc))
for mode in MODES:
    for t in T:
        rs=[x for x in carrier if x['mode']==mode and x['id'].startswith(f'T{t}-') and x['component']=='dhw_heat'];
        if len(rs)!=2:continue
        a,b=sorted(rs,key=lambda x:'SITE' in x['id']);differential.append(dict(mode=mode,table=t,calculated_SK_minus_RK=b['actual']-a['actual'],reference_difference_low=b['reference_low']-a['reference_high'],reference_difference_high=b['reference_high']-a['reference_low']))
for name,rows in [('monthly-ledger.csv',monthly),('annual-comparison.csv',annual),('carrier-intervals.csv',carrier),('rating-feasibility-months.csv',capacity),('rating-feasibility-summary.csv',bounds),('climate-differential.csv',differential),('original-source-cells.csv',source),('regression.csv',regression)]:dump(name,rows)
summary=dict(assertions=sum(counts.values()),checks=counts,monthly_states=len(monthly),annual_vectors=len(annual),carrier_comparisons=len(carrier),carrier_pass=sum(x['interval_pass'] for x in carrier),monthly_pass=sum(x['months_matched'] for x in annual),rating_states=len(capacity),regression_records=sum(x['rows'] for x in regression),source_hashes={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(sources.glob('*.pdf')) if p.name in ('OENORM_H_5056-1_2025_10_15_de.pdf','OENORM_H_5056-2_2025_10_15_de.pdf','OENORM_H_5050-2_2025_10_15_de.pdf','OENORM_H_5050-2_2026_11_01_de.pdf')});(out/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
