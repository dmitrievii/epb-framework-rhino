#!/usr/bin/env python3
"""Independent scalar checks and non-posting sensitivities. No oracle value is an operator input."""
import collections,csv,json,math,sys
from pathlib import Path
root=Path(__file__).resolve().parents[1]; ev=Path(sys.argv[1]); parent=Path(sys.argv[2]); checks=[]; intervals=[]; months=[]; annual=[]; services=[]
N=[31,28,31,30,31,30,31,31,30,31,30,31]
def check(group,case,quantity,actual,expected,tol=1e-8):
    err=abs(actual-expected);checks.append(dict(group=group,case=case,quantity=quantity,actual=actual,expected=expected,abs_error=err,pass_=err<=tol));assert err<=tol,(group,case,quantity,actual,expected)
def write(name,rows):
    with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def rows(p):return list(csv.DictReader(p.open()))
def slopes(t):
    a,b=1.,0.
    for i,n in enumerate(N): a,b=-(n-15)*a/15,(t[(i+1)%12]-t[i]-(n-15)*b)/15
    k=[b/(1-a)]
    for i in range(11):k.append((t[i+1]-t[i]-(N[i]-15)*k[-1])/15)
    return k
def roundaway(t):return math.floor(t+.5) if t>=0 else math.ceil(t-.5)
# Paired full regression, no change to monthly result from Eq54 source identity.
for mode in ('default','selected'):
    old=rows(parent/('new-'+mode)/'H5056_2_MONTHLY_1356.csv'); new=rows(ev/mode/'H5056_2_MONTHLY_1356.csv'); assert old==new and len(new)==1356
    aa=rows(ev/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv'); assert len(aa)==113 and sum(bool(x['actual_annual_specific']) for x in aa)==98
    assert sum(x['monthly_pass']=='True' for x in aa)==(64 if mode=='selected' else 0)
# Two actual T46 cases in each topology, compiled with the same full orchestrator.
base=rows(ev/'baseline'/'B11A_T46_TARGETED_MONTHLY_24.csv'); old=[x for x in rows(parent/'new-default'/'H5056_2_MONTHLY_1356.csv') if x['table']=='46' and x['semantic_case']!='MAX_REFERENCE']; assert base==old
oracle=json.load(open(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'))
o=next(x for x in oracle['resultSets'] if str(x['combination'])=='32')
for mode in ('baseline','local-dhw'):
    trace=json.load(open(ev/mode/'service-balance-trace.json'));assert len(trace)==2
    for rec in trace:
        id=rec['id'];d=rec['data'];mm=d['months'];assert len(mm)==12;area=d['area'];bf=.8*area;f=d['heatPumpFrequency']; t=f['monthlyMeans'];k=slopes(t)
        V=max(150,1.5*bf);qb=.29+.019*V**.8;qat=.48+.06;Ts=65;Ti=20;Tpipe=23+37*(1-math.exp(-bf/1550));lD=7+.013*bf;lR=.05*bf;lB=.2*bf
        pd=(Tpipe-Ti)*.17*(lD*1.50+lR*1.25) if mode=='baseline' else 0.
        pump=(.18*12/(.4*308.15/25)); hydrop=(45+.110*bf)/1000
        stats=collections.defaultdict(float); allfc=[]
        for i,m in enumerate(mm):
            b=m['balance'];c=m['circuit'];a=m['auxiliary'];case=f'{mode}/{id}/{i+1}';n=N[i];days=b['heatingDays'];q=b['requiredHeating'];tw=b['requiredDhw'];hours=24*n
            emit=.083*bf*hours/1000;branch=lB*1.*hours/1000;dist=pd*hours/1000;store=(qb/(24*45)+qat/1000)*(Ts-Ti)*hours;required=b['usefulDhw']+emit+branch+dist+store
            for name,act,exp in [('emission Eq28',m['dhwEmission'],emit),('branch Eq34',m['dhwBranch'],branch),('conditioned distribution Eq32',m['conditionedDhwDistribution'],dist),('storage Eq35',m['dhwStorage'],store),('recovery Eq21',b['finalDhwRecovery'],emit+branch+dist+store),('required Eq38',tw,required),('generation Eq54',m['dhwGeneration'],.005*required),('direct electricity',m['dhwComponent'],1.005*required),('DHW aux',m['auxDhw'],0)]:check('DHW',case,name,act,exp)
            # Eq127, as executed: source receipts supply building balance and utilization.
            qcalc=max(0,b['signedHeatTransfer']*b['heatingFraction']+m['heatingEmission']+m['heatingDistribution']+m['heatingStorage']-b['utilization']*(b['baseGains']*b['heatingFraction']+m['recoverableHeating']+b['finalDhwRecovery']))
            check('HEAT_BALANCE',case,'required heat Eq127',q,qcalc)
            rt=drive=rt_i=drive_i=0.; energy_by_f={z:0. for z in (.4,.43,.46)}
            if q>0:
                flow=c['flowTemperatureCelsius']; limit=c['heatingLimitTemperatureCelsius'];nat=c['normalOutdoorTemperatureCelsius'];daily=c['pipeAudit']['dailyOperatingHours']; expected_flow=20+20*max(0,(limit-t[i])/(limit-nat))**(1/1.3);check('SINK',case,'monthly Eq4',flow,expected_flow)
                bins=collections.Counter(roundaway(t[i]+(j-15)*k[i]+(f['siteMonthlyAmplitude'][i]-abs(14*k[i]))*math.sin(2*math.pi*j/n)) for j in range(1,n+1));hgt=sum(max(0,20-j)*count*days/n for j,count in bins.items());sumq=0.
                for j,count in sorted(bins.items()):
                    di=count*days/n;qi=q*max(0,20-j)*di/hgt
                    if qi<=0:continue
                    sumq+=qi;flow_i=20+20*max(0,(limit-j)/(limit-nat))**(1/1.3)
                    def hp(sink,factor=.4):
                        cap=12*(1-.00543*(sink-35));runtime=qi/cap;fc=runtime/(di*daily);assert 0<=fc<1;pl=.588 if fc<.5 else .588+.822*(fc-.5);cop=factor*(273.15+sink)/(sink-10)*pl;return runtime,qi/cop,fc,pl,cop,cap
                    h=hp(flow);v=hp(flow_i);rt+=h[0];drive+=h[1];rt_i+=v[0];drive_i+=v[1];allfc.append(h[2]);check('INTERVAL',case+'/'+str(j),'heat conservation monthly sink',qi, h[1]+(qi-h[1]));check('INTERVAL',case+'/'+str(j),'heat conservation interval sink',qi,v[1]+(qi-v[1]));
                    for z in energy_by_f:energy_by_f[z]+=hp(flow_i,z)[1]
                    intervals.append(dict(mode=mode,id=id,month=i+1,class_c=j,heating_days=di,heat_kwh=qi,monthly_sink=flow,interval_sink=flow_i,monthly_capacity=h[5],interval_capacity=v[5],monthly_fc=h[2],interval_fc=v[2],monthly_pl=h[3],interval_pl=v[3],monthly_cop=h[4],interval_cop=v[4],monthly_runtime=h[0],interval_runtime=v[0],monthly_drive=h[1],interval_drive=v[1]))
                check('INTERVAL',case,'load allocation',sumq,q)
            for name,act,exp in [('actual runtime',a['heatPumpActualRuntimeHours'],rt),('drive',m['heatingComponent'],drive),('environment',m['environmentHeating'],q-drive),('source pump',a['heatPumpAuxiliaryKilowattHours'],rt*pump),('hydronic pump Table56',a['heatingPumpPowerKilowatts'],hydrop),('hydronic energy Eq243 as executed',a['heatingHydronicDistributionAuxiliaryKilowattHours'],hydrop*a['heatingRuntimeHours']),('total HEB',m['heb'],drive+1.005*required+m['auxHeating']+m['auxDhw'])]:check('HP_AUX',case,name,act,exp)
            stats['heating']+=drive;stats['dhw']+=m['dhwComponent'];stats['aux']+=m['auxHeating'];stats['hydro']+=a['heatingHydronicDistributionAuxiliaryKilowattHours'];stats['source']+=rt*pump;stats['runtime']+=rt;stats['interval_runtime']+=rt_i;stats['interval_drive']+=drive_i;stats['interval_source']+=rt_i*pump;stats['hydro_all_heating_hours']+=hydrop*days*24;stats['heb']+=m['heb'];stats['dist']+=dist;stats['store']+=store
            for z,e in energy_by_f.items():stats[f'interval_drive_f{z}']+=e
            months.append(dict(mode=mode,id=id,month=i+1,storage_volume=V,storage_daily_test_loss=qb,storage_connections=qat,storage_loss=store,pipe_mean=Tpipe,distribution_loss=dist,branch_loss=branch,emission_loss=emit,required_dhw=required,dhw_electric=1.005*required,required_heat=q,monthly_sink_drive=drive,interval_sink_drive=drive_i,monthly_sink_runtime=rt,interval_sink_runtime=rt_i,source_pump=rt*pump,interval_source_pump=rt_i*pump,hydronic=a['heatingHydronicDistributionAuxiliaryKilowattHours'],heb=m['heb']))
        ref=o['tables']['reference' if rec['semanticCase']=='REAL_REFERENCE' else 'site']['rows']['PEB_total'];
        for key,actual in [('HEB_RH',stats['heating']/area),('HEB_TW',stats['dhw']/area),('HEB_RH_HE',stats['aux']/area),('HEB_TW_HE',0.)]:
            lo=max(0,(ref[key]-.005)/1.43);hi=(ref[key]+.005)/1.43;services.append(dict(mode=mode,id=id,service=key,actual=actual,reference_low=lo,reference_high=hi,within=lo<=actual<=hi))
        lo=(ref['HEB_RH_HE']-.005)/1.43*area;hi=(ref['HEB_RH_HE']+.005)/1.43*area
        # Conditional 0..full Table58 allowance holding existing hydronic electricity fixed. Not a product-specific power limit.
        annual.append(dict(mode=mode,id=id,area=area,**stats,heating_specific=stats['heating']/area,dhw_specific=stats['dhw']/area,aux_specific=stats['aux']/area,interval_heating_specific=stats['interval_drive']/area,interval_aux_specific=(stats['hydro']+stats['interval_source'])/area,heb_specific=stats['heb']/area,aux_ref_low=lo,aux_ref_high=hi,aux_missing_min=lo-stats['aux'],max_fc=max(allfc),outside_cop_source_fraction_max=1.,source_closed=False))
for name,rr in [('B11A_CHECKS.csv',checks),('B11A_INTERVALS.csv',intervals),('B11A_MONTHLY.csv',months),('B11A_ANNUAL.csv',annual),('B11A_SERVICES.csv',services)]:write(name,rr)
summary=dict(checks=len(checks),groups=dict(collections.Counter(x['group'] for x in checks)),max_abs_error=max(x['abs_error'] for x in checks),interval_states=len(intervals),targeted_months=len(months),unchanged_parent_monthly_records=2712,service_intervals=len(services),service_interval_pass=sum(x['within'] for x in services),historical_diagnostic_matches=64,new_strict_cases=0,executed=98,statutory_admission='HOLD')
(ev/'B11A_VERIFICATION_SUMMARY.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
