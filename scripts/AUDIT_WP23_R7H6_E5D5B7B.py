#!/usr/bin/env python3
"""Independent scalar implementation of the Table 3/7 EFH district heating fixture.
No imports of solver code or oracle in calculate(). Oracle/compiled receipts read only by compare().
Two explicitly ambiguous fixture parameters (3/3 era; storage-free circulation temperature)
are not represented as uniquely determined source inputs. The default 55 C is a Table 16 analogy.
"""
import argparse,csv,json,math,hashlib
from pathlib import Path
DAYS=[31,28,31,30,31,30,31,31,30,31,30,31]
# H5056-2 Table 3; B8110-6-2 Tables 1-3; B8110-5 Tables 4,5,7,9.
BGF=12*8*2; BF=.8*BGF; V=12*8*6; VV=BF*2.6; TI=20; WWWB=21; QI=2.6875
# B8110-6-1 Tables 4/5, Eq.12 minimum 10%, Eq.16, Eq.78.
LT=( (2*(12+8)*6-24)*.26+24*1.1+96*.15*.9+96*.49*.9 )*1.1
LV=.34*VV*.28; TAU=10*V/(LT+LV); A=1+TAU/15
# B8110-5 Annex A.1/A.2; orientations S, E/W, N.
RK_T=[.47,2.73,6.81,11.62,16.20,19.33,21.12,20.56,17.03,11.64,6.16,2.19]
RK_S=[39.63,60.16,78.40,78.97,87.41,77.61,81.90,87.26,82.15,70.14,41.85,34.40]
RK_EW=[19.66,32.39,52.54,67.69,88.95,88.48,93.14,81.72,60.37,41.18,20.14,14.74]
RK_N=[13.11,21.08,28.36,39.48,55.21,58.99,59.42,44.32,35.63,23.81,13.22,9.60]
# B8110-5 Annex B.4 lower altitude branch, D.4/D.11, E.2 90-degree rows.
ZA_A=[-.379,2.260,6.940,12.160,16.462,20.071,21.774,21.181,17.296,11.500,5.870,1.699]
ZA_B=[-.423,-.458,-.521,-.613,-.602,-.610,-.597,-.607,-.495,-.413,-.486,-.566]
ZA_2=[-2.6936e-7,-1.3374e-6,-1.8992e-6,-6.4411e-8,4.3317e-6,4.6386e-6,8.1073e-7,-4.3714e-6,-4.1709e-6,-5.5330e-7,-2.6344e-6,2.0869e-6]
ZA_1=[.0085036,.015102,.024724,.019771,-.00026092,-.0050671,.0046983,.020806,.033039,.013838,.017721,.0043199]
ZA_0=[30.660,47.541,73.458,101.38,142.99,142.95,144.77,121.37,81.994,58.451,28.325,22.903]
ZA_FS=[1.54,1.26,.96,.70,.55,.49,.51,.62,.83,1.15,1.48,1.70]
ZA_FEW=[.66,.63,.63,.60,.58,.57,.58,.60,.62,.64,.65,.67]
ZA_FN=[.39,.36,.33,.35,.36,.38,.37,.33,.36,.34,.39,.40]

def climate(site):
    if not site: return RK_T,RK_S,RK_EW,RK_N,-13.0
    h=750
    t=[a+b*h/100 for a,b in zip(ZA_A,ZA_B)]
    glob=[a*h*h+b*h+c for a,b,c in zip(ZA_2,ZA_1,ZA_0)]
    return t,*[[g*f for g,f in zip(glob,fac)] for fac in (ZA_FS,ZA_FEW,ZA_FN)],-13.4

def eta(g,a):
    if g<0: raise ValueError('negative ratio outside heating utilization domain')
    return a/(a+1) if abs(g-1)<1e-12 else (1-g**a)/(1-g**(a+1))

def h5050_useful(loss,gains):
    # H5050-1 Eq.50-57; fixture gains are positive; signed loss retained.
    if loss<=0 or gains/loss>2: return 0.0
    return max(0,loss-eta(gains/loss,A)*gains)

def calculate(site,pipe_u=.20,tw_temp=55,extra_ach=0,heating_pump_basis='heating',design_override=None):
    t,s,ew,n,design=climate(site)
    if design_override is not None: design=design_override
    # independent upstream B8110; Ql Eq. monthly conductance; gains Eq.63,66,69,70.
    qloss=[(LT+LV)*(TI-x)*24*d/1000 for x,d in zip(t,DAYS)]
    qgain=[QI*BF*24*d/1000+(12*ss+9.6*ee+2.4*nn)*.7*.65*.65*.9*.98 for d,ss,ee,nn in zip(DAYS,s,ew,n)]
    # H5056 Eq.8,28,29,32,34,21; Tables 4,5,7,8,9,10,11.
    dhw=[]
    for d in DAYS:
        hours=d*24
        useful=WWWB*BGF*d/1000
        emission=.083*BF*hours/1000
        distribution=(tw_temp-TI)*pipe_u*((7+.013*BF+6+.013*BF)*1.7+(.05*BF+.05*BF)*1.35)*hours/1000
        branch=.20*BF*2.42*hours/1000
        recovery=emission+distribution+branch
        # Eq.44,226,229,230; Eq.38,56,121.
        dhw_nominal=WWWB/1000*BF*6
        circ=.001*(27+.011*BF)*hours
        exchanger=.005*(44+.076*BF)*2.5*useful/dhw_nominal
        req=useful+recovery-.5*(circ+exchanger)
        dhw.append(dict(usefulDhw=useful,dhwEmission=emission,conditionedDhwDistribution=distribution,dhwBranch=branch,dhwDistribution=distribution+branch,recovery=recovery,dhwDistributionAux=circ,dhwExchangerAux=exchanger,requiredDhw=req,dhwGeneration=.02*req,dhwComponent=1.02*req,auxDhw=circ+exchanger,dhwNominal=dhw_nominal))
    raw=[(g+w['recovery'])/l for g,w,l in zip(qgain,dhw,qloss)]
    gamma=[x if x>=0 else next(raw[(i+j)%12] for j in range(1,13) if raw[(i+j)%12]>0) for i,x in enumerate(raw)]
    out=[]
    for i,(d,te,l,g,w) in enumerate(zip(DAYS,t,qloss,qgain,dhw)):
        # Eq.59-63; H5050 useful heating with DHW recovery determines heated-month flag.
        useful=h5050_useful(l,g+w['recovery']); hd=d if useful>1e-12 else 0
        lo,hi=sorted(((gamma[(i-1)%12]+gamma[i])/2,(gamma[i]+gamma[(i+1)%12])/2)); lim=(A+1)/A
        if hi<lim: f=1.
        elif lo>lim: f=0.
        elif gamma[i]>lim: f=.5*(lim-lo)/(gamma[i]-lo)
        else: f=.5+.5*(lim-gamma[i])/(hi-gamma[i])
        # Eq.2-6,64-70; Tables 2,3,22-28.
        tl=TI-(15+TAU)*(g+w['recovery'])/((30+TAU)*(LT+LV)*.001*24*d)
        load=max(0,(tl-te)/(tl-design)); mean=TI+((70+55)/2-TI)*load**(1/1.3)
        emit=(1.83+.25)*BF*24*hd/1000
        pipe_conductance=(7.5+.048*BF)*pipe_u*1.7+.1*BF*pipe_u*1.35+.7*BF*.45*1.09
        dist=pipe_conductance*max(0,mean-TI)*24*hd/1000
        # Eq.74,19,17/18; additional 0.05 ACH is explicitly a separate hypothesis.
        lfh=max(0,(l+.34*VV*extra_ach*(TI-te)*24*d/1000)*f)
        gains=g*f+emit+dist+w['recovery']; util=eta(gains/lfh,A) if lfh>0 else 0.
        req=max(0,lfh+emit+dist-util*gains)
        # Eq.121 combined secondary exchanger; loss allocated by required heat.
        hg=.02*req
        # Eq.243, Table 56; missing P_H,WT mapped to Eq.76 design rating (baseline analogy).
        p=(LT+LV)*(TI-design)/1000 if heating_pump_basis=='heating' else w['dhwNominal']
        aux=(.001*(44+.076*BF))*req/p
        out.append(dict(month=i+1,signedHeatTransfer=l,baseGains=g,numericalParameter=A,heatingDays=hd,heatingFraction=f,meanHeatingCircuitTemperatureCelsius=mean,heatingEmission=emit,heatingDistribution=dist,recoverableHeating=emit+dist,utilization=util,requiredHeating=req,heatingGeneration=hg,heatingComponent=req+hg,auxHeating=aux,h5050UsefulHeating=useful,heb=req+hg+aux+w['dhwComponent']+w['auxDhw'],**w))
    return out

def main():
    parser=argparse.ArgumentParser();parser.add_argument('trace',type=Path);parser.add_argument('output',type=Path);args=parser.parse_args(); args.output.mkdir(parents=True,exist_ok=True)
    # Targets ONLY compared after calculation. H5056-2 Table 7 F1/F3, independent transcription.
    targets={'RK':[2909.28,2281.07,1929.41,1200.91,521.79,504.96,521.79,521.79,504.96,1307.58,2055.11,2690.31], 'SK':[3419.50,2728.50,2411.01,1725.39,1168.30,773.79,521.79,521.79,892.81,1722.69,2527.06,3309.64]}
    annual={'RK':88.28,'SK':113.14}
    b8110=[2269.37,1647.75,1182.70,489.81,59.97,0,0,0,33.84,586.50,1409.01,2057.57]
    cases={'RK':'T7-F1-REAL_REFERENCE','SK':'T7-F3-REAL_SITE'}; trace={x['id']:x['data']['months'] for x in json.loads(args.trace.read_text()) if x['id'] in cases.values()}
    # Source-defined alternatives independently selected; no target-driven parameters.
    modes={'modern55':{},'pre2025_55':{'pipe_u':.24},'modern60_analogy':{'tw_temp':60},'pre2025_55_add_vent':{'pipe_u':.24,'extra_ach':.05},'pre2025_55_dhw_rating':{'pipe_u':.24,'heating_pump_basis':'dhw'}}
    rows=[]; differential=[]; totals=[]; checks=0
    for c,case in cases.items():
        for mode,kw in modes.items():
            result=calculate(c=='SK',**kw)
            for m,target in zip(result,targets[c]): rows.append(dict(climate=c,mode=mode,**m,reference=target,residual=m['heb']-target,pass_month=abs(m['heb']-target)<=.0050001))
            errors=[abs(m['heb']-v) for m,v in zip(result,targets[c])]; spec=sum(m['heb'] for m in result)/BGF
            totals.append(dict(climate=c,mode=mode,annual_specific=spec,reference_annual=annual[c],max_monthly=max(errors),passed_months=sum(e<=.0050001 for e in errors),annual_pass=abs(spec-annual[c])<=.0050001))
            if mode!='modern55':continue
            for m,b in zip(result,trace[case]):
                for k,v in m.items():
                    if k in b: bv=b[k]
                    elif k in b['balance']: bv=b['balance'][k]
                    elif k in b['circuit']: bv=b['circuit'][k]
                    elif k=='recovery':bv=b['balance']['finalDhwRecovery']
                    elif k=='dhwNominal':bv=b['generation']['dhwNominalPowerPerSystemKilowatts']
                    else:continue
                    delta=v-bv; differential.append(dict(climate=c,month=m['month'],quantity=k,independent=v,compiled=bv,delta=delta,pass_arithmetic=abs(delta)<=1e-8)); checks+=1
    def write(name,data):
        with (args.output/name).open('w',newline='') as f: w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
    write('independent_monthly.csv',rows);write('differential.csv',differential);write('annual_comparison.csv',totals)
    # Matched-input replay: use the actual compiled NAT ONLY as a differential control, not a reference candidate.
    matched=[]
    for c,case in cases.items():
        actual_nat=trace[case][0]['circuit']['normalOutdoorTemperatureCelsius']
        for x,y in zip(calculate(c=='SK',design_override=actual_nat),trace[case]):
            for k,v in x.items():
                if k in y: b=y[k]
                elif k in y['balance']: b=y['balance'][k]
                elif k in y['circuit']: b=y['circuit'][k]
                elif k=='recovery':b=y['balance']['finalDhwRecovery']
                elif k=='dhwNominal':b=y['generation']['dhwNominalPowerPerSystemKilowatts']
                else:continue
                matched.append(dict(climate=c,month=x['month'],quantity=k,independent=v,compiled=b,delta=v-b,pass_arithmetic=abs(v-b)<=1e-8))
    write('matched_nat_differential.csv',matched)
    raw=calculate(False);up=[dict(month=i+1,calculated=h5050_useful(m['signedHeatTransfer'],m['baseGains']),reference=b8110[i]) for i,m in enumerate(raw)];write('b8110_upstream_control.csv',up)
    summary=dict(geometry=dict(BGF=BGF,BF=BF,V=V,VV=VV,LT=LT,LV=LV,tau=TAU,a=A),b8110_control_pass=sum(abs(x['calculated']-x['reference'])<=.0050001 for x in up),differential_checks=checks,differential_pass=sum(x['pass_arithmetic'] for x in differential),differential_max=max(abs(x['delta']) for x in differential),modes=totals,source_admission=False,matched_nat_checks=len(matched),matched_nat_pass=sum(x['pass_arithmetic'] for x in matched),matched_nat_max_heb=max(abs(x['delta']) for x in matched if x['quantity']=='heb'))
    (args.output/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
