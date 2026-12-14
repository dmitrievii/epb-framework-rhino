#!/usr/bin/env python3
"""Nonposting independent H5056 equipment-ownership replay and H5050 cross-standard constraints.
No target-derived coefficients. B7E independently calculates the building and system terms;
this module changes only the presence of the separate DHW pump and ownership of combined runtime.
The inherited full-month and insulation-era hypotheses remain explicitly nonadmitted.
"""
import argparse, csv, hashlib, json, math, re, subprocess
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B7E as b

TOL=0.005
METRICS=('PEB','PEB_nonrenewable','PEB_renewable','CO2eq')
COMPONENTS=('DHW_heat','DHW_electricity','heating_heat','heating_electricity')
# OIB RL6 September 2025 §7, ex ante 2026–2035: nonrenewable district heating, electricity.
FACTORS=((1.19,1.43,1.19,1.43),(.8,.43,.8,.43),(.39,1.,.39,1.),(.118,.074,.118,.074))
TABLES={7:(7,8),22:(25,26),28:(43,44)}
MODES={'inherited_full':(True,True,False),'omit_separate_pump':(True,False,False),'shared_runtime_only':(True,True,True),'combined_ownership_full':(True,False,True),'combined_ownership_fractional':(False,False,True)}

def forward(table,site,mode):
    full,separate,shared=MODES[mode]; result=[]
    for x in b.calculate(table,site,full):
        # Thermal requirement: Eq38; only credit the actually represented auxiliary devices.
        circ=x['dhw_circ']; ex=x['dhw_exchanger'] if separate else 0.
        tw=x['dhw_useful']+x['dhw_emission']+x['dhw_pipes']+x['dhw_branch']-.5*(circ+ex)
        h=x['requiredHeating']; nominal=x['dhw_nominal']; pump=.001*(44+.076*x['bf'])
        # Eq108 combined runtime versus service-allocated runtime; Eq243 pump energy.
        runtime=(h+tw if shared else h)/nominal
        flows=(1.02*tw,circ+ex,1.02*h,pump*runtime)
        result.append(dict(month=x['month'],bgf=x['bgf'],days=x['days'],outdoorC=x['te'],heatingDays=x['heatingDays'],heatingFraction=x['fraction'],requiredDhw=tw,requiredHeating=h,nominalExchangerKW=nominal,sharedPumpKW=pump,sharedRuntimeHours=runtime,dhwCirculationKWh=circ,separateDhwExchangerAuxKWh=ex,dhwAuxRecoveryKWh=.5*(circ+ex),**dict(zip(COMPONENTS,flows)),HEB=sum(flows),sourceAdmission=False))
    return result

def read_tables(pdf):
    pages=subprocess.check_output(['pdftotext','-layout',str(pdf),'-'],text=True).split('\f');out={}
    for n in (7,8,25,26,43,44):
        pattern=rf'Tabelle {n}\s+—\s+Ergebnisse'; matches=[(i,p) for i,p in enumerate(pages,1) if re.search(pattern,p)];assert len(matches)==1,(pdf,n,matches)
        i,p=matches[0];block=re.split(pattern,p,maxsplit=1)[1];block=re.split(r'(?:Tabelle \d+\s+—\s+Ergebnisse|Spezifische Werte|In Analogie)',block,maxsplit=1)[0]
        nums=[re.findall(r'\d+,\d{2}',l) for l in block.splitlines()];rows=[[float(x.replace(',','.')) for x in v] for v in nums if len(v)==9];assert len(rows)==4,(n,rows)
        out[n]=(i,rows)
    return out

def main():
    a=argparse.ArgumentParser();a.add_argument('out',type=Path);a.add_argument('sources',type=Path);a.add_argument('b7e',type=Path);args=a.parse_args();E=args.out;E.mkdir(parents=True,exist_ok=True)
    monthly=[];annual=[];split=[];aggregate=[];intervals=[];differential=[];manifest=[]
    refs={};
    for edition,filename in [(2025,'OENORM_H_5050-2_2025_10_15_de.pdf'),(2026,'OENORM_H_5050-2_2026_11_01_de.pdf')]:
        pdf=args.sources/filename;refs[edition]=read_tables(pdf);manifest.append(dict(file=filename,sha256=hashlib.sha256(pdf.read_bytes()).hexdigest(),role='annual service/carrier validation'))
    assert refs[2025]==refs[2026]
    for filename in ['OENORM_H_5056-1_2025_10_15_de.pdf','OENORM_H_5056-2_2025_10_15_de.pdf','OENORM_B_8110-5_2019_01_15_de.pdf','OENORM_B_8110-5_2025_10_15_de.pdf','OENORM_B_8110-6-1_2025_10_15_de.pdf','OENORM_B_8110-6-2_2025_10_15_de.pdf','OENORM_H_5050-1_2025_10_15_de.pdf']:
        pdf=args.sources/filename;manifest.append(dict(file=filename,sha256=hashlib.sha256(pdf.read_bytes()).hexdigest(),role='inherited source-defined inputs and equations'))
    compiled=json.loads((args.b7e/'exact-full/service-balance-trace.json').read_text());traces={x['id']:x['data']['months'] for x in compiled}
    # The target values are read only after forward simulation.
    for table in TABLES:
        for site in (False,True):
            case=f'T{table}-F{3 if site else 1}-REAL_{"SITE" if site else "REFERENCE"}';h50table=TABLES[table][int(site)]
            all_forward={mode:forward(table,site,mode) for mode in MODES}
            targets={int(x['month']):float(x['expected_heb_kwh']) for x in csv.DictReader((args.b7e/'exact-full/H5056_2_MONTHLY_1356.csv').open()) if x['id']==case};assert len(targets)==12
            target_annual=next(float(x['official_annual_specific']) for x in csv.DictReader((args.b7e/'exact-full/H5056_2_FINAL_RECERTIFICATION_113.csv').open()) if x['id']==case)
            for mode,rows in all_forward.items():
                bgf=rows[0]['bgf'];totals=[sum(x[k] for x in rows) for k in COMPONENTS];err=[x['HEB']-targets[x['month']] for x in rows];spec=sum(totals)/bgf
                for x,d in zip(rows,err):monthly.append(dict(mode=mode,case=case,**x,publishedHEB=targets[x['month']],residual=d,passMonth=abs(d)<=TOL))
                annual.append(dict(mode=mode,case=case,bgf=bgf,**dict(zip(COMPONENTS,totals)),specificHEB=spec,publishedSpecificHEB=target_annual,annualPass=abs(spec-target_annual)<=TOL,passedMonths=sum(abs(d)<=TOL for d in err),maximumMonthlyResidual=max(map(abs,err)),sourceAdmission=False))
                if mode not in ('inherited_full','combined_ownership_full'):continue
                for edition,tables in refs.items():
                    page,values=tables[h50table]
                    for i,(metric,fs,row) in enumerate(zip(METRICS,FACTORS,values)):
                        for k,energy,factor,target in zip(COMPONENTS,totals,fs,row[:4]):
                            pred=energy*factor/bgf;split.append(dict(edition=edition,h5050Table=h50table,page=page,case=case,mode=mode,component=k,metric=metric,annualKWh=energy,factor=factor,calculated=pred,published=target,delta=pred-target,passRounded=abs(pred-target)<=TOL))
                    for metric,fs,row in zip(METRICS,FACTORS,values):
                        pred=sum(v*f/bgf for v,f in zip(totals,fs));target=row[4];aggregate.append(dict(edition=edition,h5050Table=h50table,case=case,mode=mode,metric=metric,calculated=pred,published=target,delta=pred-target,passRounded=abs(pred-target)<=TOL))
                    for j,k in enumerate(COMPONENTS):
                        lower=max(0,max((values[i][j]-TOL)*bgf/FACTORS[i][j] for i in range(4)));upper=min((values[i][j]+TOL)*bgf/FACTORS[i][j] for i in range(4));assert lower<=upper
                        intervals.append(dict(edition=edition,h5050Table=h50table,case=case,mode=mode,component=k,lowerKWh=lower,upperKWh=upper,calculatedKWh=totals[j],intervalPass=lower<=totals[j]<=upper))
                if mode=='combined_ownership_full':
                    for x,m in zip(rows,traces[case]):
                        aux=m['auxiliary'];tw=m['balance']['requiredDhw']+m['dhwExchangerAux']*.5; h=m['balance']['requiredHeating'];p=aux['dhwChargingPowerKilowatts'];pump=aux['heatingPumpPowerKilowatts']; v=(1.02*tw,m['dhwDistributionAux'],1.02*h,pump*(h+tw)/p);actual=[x[k] for k in COMPONENTS]
                        for k,y,z in zip(COMPONENTS,actual,v):differential.append(dict(case=case,month=x['month'],component=k,independent=y,compiledInputReconstruction=z,delta=y-z,parity=abs(y-z)<1e-7))
    for name,rows in [('monthly_comparison',monthly),('annual_comparison',annual),('h5050_split_comparison',split),('h5050_component_intervals',intervals),('h5050_heb_aggregate_comparison',aggregate),('compiled_input_differential',differential),('source_manifest',manifest)]:b.write(E/(name+'.csv'),rows)
    selected=[x for x in annual if x['mode']=='combined_ownership_full'];s=[x for x in split if x['mode']=='combined_ownership_full'];old=[x for x in split if x['mode']=='inherited_full'];si=[x for x in intervals if x['mode']=='combined_ownership_full'];assert len(selected)==6 and all(x['passedMonths']==12 and x['annualPass'] for x in selected);assert len(s)==192 and all(x['passRounded'] for x in s);assert len(si)==48 and all(x['intervalPass'] for x in si);assert len(differential)==288 and all(x['parity'] for x in differential)
    ag=[x for x in aggregate if x['mode']=='combined_ownership_full'];assert len(ag)==48 and all(x['passRounded'] for x in ag)
    summary=dict(h5050UniqueAggregateCells=24,h5050AggregatePass=len(ag),referenceMonthlyPass=72,completeNumericalVectors=6,annualSpecificPass=6,sourceAdmission=False,productionPolicyChanged=False,h5050UniqueSplitCells=96,h5050EditionChecks=len(s),h5050SplitPass=sum(x['passRounded'] for x in s),h5050InheritedSplitPass=sum(x['passRounded'] for x in old),h5050ComponentIntervals=len(si),h5050IntervalPass=sum(x['intervalPass'] for x in si),compiledInputComparisons=len(differential),maxCompiledInputDifference=max(abs(x['delta']) for x in differential),maxMonthlyResidual=max(x['maximumMonthlyResidual'] for x in selected),modes=len(MODES),monthlyComparisons=len(monthly),compiledCandidateExecuted=False,referenceSourceLineage='two H5050 editions repeat same data; cross-standard corroboration, not independent original calculator',historicalPrimarySourceComplete=False)
    (E/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
