#!/usr/bin/env python3
"""Independent B7C boundary replay. B7B supplies upstream scalar equations, never targets.
Historical B8110-5 profile is unavailable: historical 18 Wh/m2/d is a sensitivity only.
Full-month balance and swapped-area auxiliary route are deliberately nonposting hypotheses.
"""
import argparse,csv,json,math
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B7B as b
TARGETS={'RK':[2909.28,2281.07,1929.41,1200.91,521.79,504.96,521.79,521.79,504.96,1307.58,2055.11,2690.31], 'SK':[3419.50,2728.50,2411.01,1725.39,1168.30,773.79,521.79,521.79,892.81,1722.69,2527.06,3309.64]}
ANNUAL={'RK':88.28,'SK':113.14}; TOL=.0050001
# (pipe coefficient, full active balance, heating pump uses DHW rating, auxiliary area interpretation)
MODES={'modern_literal':(.20,False,False,'literal'),'historical_insulation':(.24,False,False,'literal'),'combined_rating':(.24,False,True,'literal'),'full_active':(.24,True,False,'literal'),'full_active_combined':(.24,True,True,'literal'),'full_active_runtime_BF':(.24,True,True,'runtime_BF'),'full_active_rating_BGF':(.24,True,True,'rating_BGF'),'full_active_swapped_area_NEGATIVE_CONTROL':(.24,True,True,'swapped')}
def replay(site,pipe_u,full,rating,area):
    out=[]
    for i,m in enumerate(b.calculate(site,pipe_u=pipe_u)):
        days=b.DAYS[i]; l=m['signedHeatTransfer']; g=m['baseGains']; r=m['recovery']; e=m['heatingEmission']; d=m['heatingDistribution']; a=m['numericalParameter']
        f=float(m['heatingDays']>0) if full else m['heatingFraction']
        lf=max(0,l*f); gf=g*f; gains=gf+e+d+r; eta=b.eta(gains/lf,a) if lf>0 else 0.
        h=max(0,lf+e+d-eta*gains)
        p=m['dhwNominal'] if rating else (b.LT+b.LV)*(b.TI-b.climate(site)[4])/1000
        heatpump=.001*(44+.076*b.BF)*h/p
        # Keep useful demand for thermal energy unchanged; vary ONLY auxiliary runtime input/denominator.
        numerator=m['usefulDhw']*(b.BF/b.BGF if area in ('runtime_BF','swapped') else 1)
        denom=m['dhwNominal']*(b.BGF/b.BF if area in ('rating_BGF','swapped') else 1)
        runtime=2.5*numerator/denom
        exchanger=.005*(44+.076*b.BF)*runtime
        req=m['usefulDhw']+r-.5*(m['dhwDistributionAux']+exchanger)
        hgen=.02*h; twgen=.02*req
        heb=h+hgen+heatpump+req+twgen+m['dhwDistributionAux']+exchanger
        out.append(dict(month=i+1,days=days,BF=b.BF,BGF=b.BGF,dailyDhw=b.WWWB,pipe_u=pipe_u,heatingDays=m['heatingDays'],originalFraction=m['heatingFraction'],fraction=f,loss=lf,baseGains=gf,recoverableHeating=e+d,recoverableDhw=r,emission=e,distribution=d,parameter=a,utilization=eta,requiredHeating=h,heatingPumpRating=p,heatingPumpAux=heatpump,usefulDhw=m['usefulDhw'],dhwNominal=m['dhwNominal'],exchangerRuntimeNumerator=numerator,exchangerRuntimeDenominator=denom,exchangerRuntime=runtime,exchangerAux=exchanger,circulationAux=m['dhwDistributionAux'],requiredDhw=req,heatingGeneration=hgen,dhwGeneration=twgen,heb=heb))
    return out

def summer(days,rate,pipe_u=.24):
    # Historical and current H5056 share this summer operator. Historical profile input not yet independently verified.
    bf,bgf=b.BF,b.BGF; useful=rate*bgf*days/1000; hours=24*days
    e=.083*bf*hours/1000; d=35*pipe_u*((13+.026*bf)*1.7+.10*bf*1.35)*hours/1000; branch=.20*bf*2.42*hours/1000
    c=.001*(27+.011*bf)*hours; p=rate*bf*6/1000; ex=.005*(44+.076*bf)*2.5*useful/p
    req=useful+e+d+branch-.5*(c+ex); return dict(useful=useful,emission=e,distribution=d,branch=branch,circ=c,nominal=p,exchanger=ex,required=req,heb=1.02*req+c+ex)

def write(path,rows):
    with path.open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def main():
    ap=argparse.ArgumentParser();ap.add_argument('output',type=Path);o=ap.parse_args().output;o.mkdir(parents=True,exist_ok=True)
    results=[]; annual=[]; kernel=[]
    for c in TARGETS:
        for name,args in MODES.items():
            rr=replay(c=='SK',*args); errors=[r['heb']-t for r,t in zip(rr,TARGETS[c])]
            for r,t,err in zip(rr,TARGETS[c],errors):
                results.append(dict(climate=c,mode=name,**r,reference=t,residual=err,residualPerDay=err/r['days'],pass_month=abs(err)<=TOL))
                kernel.append(dict(climate=c,mode=name,**r))
            h=sum(r['heb'] for r in rr)/b.BGF; annual.append(dict(climate=c,mode=name,annual=h,referenceAnnual=ANNUAL[c],annualResidual=h-ANNUAL[c],maxMonthly=max(map(abs,errors)),passedMonths=sum(abs(x)<=TOL for x in errors),summerCells=sum(r['heatingDays']==0 for r in rr),summerPassed=sum(r['heatingDays']==0 and abs(x)<=TOL for r,x in zip(rr,errors))))
    hist=[]
    for ed,days,target in [(2019,30,487.42),(2019,31,503.66),(2024,30,487.42),(2024,31,503.66),(2025,30,504.96),(2025,31,521.79)]:
        for rate,mode in [(21,'2025_profile_matched_input'),(18,'unverified_18_sensitivity')]:
            s=summer(days,rate); hist.append(dict(edition=ed,days=days,profile=rate,profileStatus=mode,**s,target=target,residual=s['heb']-target,pass_month=abs(s['heb']-target)<=TOL))
    inverse=[]
    for c in TARGETS:
        for m,t in zip(replay(c=='SK',*MODES['full_active_combined']),TARGETS[c]):
            # Inverse output, NEVER used by the forward model.
            e=m['exchangerAux']; residual=m['heb']-t; implied=e-residual/.49
            inverse.append(dict(climate=c,month=m['month'],days=m['days'],residual=residual,residualPerDay=residual/m['days'],nominal=m['dhwNominal'],impliedAux=implied,impliedRating=m['dhwNominal']*e/implied,impliedAuxRatio=implied/e))
    write(o/'monthly_comparison.csv',results);write(o/'annual_comparison.csv',annual);write(o/'historical_summer.csv',hist);write(o/'inverse_auxiliary_diagnostic.csv',inverse)
    (o/'kernel_inputs.json').write_text(json.dumps(kernel,indent=2)+'\n')
    assert len(results)==192 and len(hist)==12
    for c in TARGETS:
        modern=replay(c=='SK',*MODES['modern_literal']);old=b.calculate(c=='SK')
        assert max(abs(x['heb']-y['heb']) for x,y in zip(modern,old))<1e-8
        a=replay(c=='SK',*MODES['full_active_combined']);z=replay(c=='SK',*MODES['full_active_swapped_area_NEGATIVE_CONTROL'])
        for x,y in zip(a,z):
            assert abs(y['heb']-x['heb']-.49*(y['exchangerAux']-x['exchangerAux']))<1e-8
            assert abs(y['exchangerAux']/x['exchangerAux']-(b.BF/b.BGF)**2)<1e-12
    selected=[r for r in results if r['mode']=='full_active_swapped_area_NEGATIVE_CONTROL']; good=[r for r in selected if r['pass_month']]; assert len([r for r in selected if r['heatingDays']==0 and r['pass_month']])==7
    summary=dict(monthlyComparisons=len(results),historicalComparisons=len(hist),selectedPassed=len(good),selectedTotal=len(selected),selectedMax=max(abs(r['residual']) for r in selected),summerPassed=sum(r['pass_month'] and r['heatingDays']==0 for r in selected),sourceAdmission=False,annual=annual)
    (o/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
