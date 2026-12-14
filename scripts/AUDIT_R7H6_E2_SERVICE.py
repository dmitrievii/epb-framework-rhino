#!/usr/bin/env python3
"""Independent E2 service and equipment-capacity audit from accepted E1-format ZIPs.
The pre-curtailment request is not an unlimited ideal-load estimate: it may be
rated-capacity limited. Temperature degree-hours are reported separately, for
installed services only. DHW litres are equivalent delivery at requested tap T.
"""
import argparse, collections, json, math, pathlib, zipfile, datetime, csv, io
from AUDIT_R7H6_E1_EXPORT import audit

def verify(path):
    base=audit(path)
    result=json.loads(path.with_name(path.name.replace('.physical.zip','.json')).read_text())
    case=result['Case']; service=result['Service']
    def need(ok,msg):
        if not ok:raise ValueError(msg)
    def eq(a,b,msg):need(math.isfinite(a) and math.isfinite(b) and abs(a-b)<=1e-7+1e-9*max(abs(a),abs(b)),f'{msg}: {a} != {b}')
    sums={z:collections.defaultdict(float) for z in service};simultaneous=0;above=0;short=0
    with zipfile.ZipFile(path) as archive:
        def lines(n):
            with archive.open(n) as f:
                for line in f:yield json.loads(line)
        for row in lines('hourly/thermal.jsonl'):
            if row['initialization']:continue
            t=row['state']; d=t['deliveredHvacWatts'];req=t['requestedPhysicalHvacWatts'];need(d.keys()==req.keys()==service.keys(),'zone coverage')
            simultaneous+=any(x>1e-6 for x in d.values()) and any(x< -1e-6 for x in d.values())
            for z in d:
                a=sums[z];q=req[z]/1000;v=d[z]/1000
                for label,sign,installed in [('Heating',1,service[z]['HeatingInstalled']),('Cooling',-1,service[z]['CoolingInstalled'])]:
                    r=max(0,sign*q);e=max(0,sign*v);deficit=max(0,r-e)
                    a['Requested'+label+'Kwh']+=r;a['Delivered'+label+'Kwh']+=e;a['Unserved'+label+'Kwh']+=deficit;short+=deficit
                    k=t['unmet'+label+'SetpointKelvin'][z];need(math.isfinite(k) and k>=0,'setpoint residual')
                    if installed and k>.01:a[label+'UnmetHours']+=1;a[label+'DegreeHours']+=k
                    if not installed:need(e<=1e-9,'disabled service delivered')
                above+=max(0,abs(v)-abs(q))
        for z,a in sums.items():
            for key,value in service[z].items():
                if key not in ('HeatingInstalled','CoolingInstalled'):eq(a[key],value,z+' '+key)
        eq(short,result['RequestShortfallKwh'],'request deficit');eq(above,result['DeliveryAboveRequestKwh'],'delivery excess');eq(simultaneous,result['SimultaneousHeatingCoolingHours'],'simultaneous hours')
        cap_peak=0;simultaneous_units=0;wrong_bivalence_hours=0;ahu_supply_shortfall_hours=0;ahu_supply_shortfall_gkg_hours=0;ahu_reheat_unmet_hours=0;cond=0;water=0;coil_h=0;coil_c=0;dhw=0;ahu_count=0
        with archive.open('hourly/calendar.csv') as f:calendar=list(csv.DictReader(io.TextIOWrapper(f,encoding='utf8',newline='')))
        for row in lines('hourly/ledger.jsonl'):
            if row['initialization']:continue
            h=row['hourIndex'];q=collections.defaultdict(float);ch=0;cc=0;bh=0;bc=0
            for p in row['postings']:
                if p['type']=='GeneratorTransfer' and p['from'].startswith('generator/'):q[p['from']]+=abs(p['signedKwh'])
                if p['type']=='DhwDelivery':dhw+=p['signedKwh']
                if p['type']=='CoilAirTransfer':ch+=max(0,p['signedKwh']);cc+=max(0,-p['signedKwh'])
            cap_peak=max(cap_peak,max(q.values(),default=0))
            if case=='e2-shortage':need(sum(q.values())<=.15+1e-8,'0.15 kW shared capacity exceeded')
            if case=='e2-shared-ahu':need(sum(q.values())<=.8+1e-8,'0.8 kW shared room/AHU capacity exceeded')
            if case=='e2-wet-reheat':need(q['generator/CH']<=3+1e-8 and q['generator/RH']<=4+1e-8,'cooling/reheat capacity exceeded')
            if case=='e2-bivalent':
                simultaneous_units+=sum(v>1e-9 for v in q.values())>1
                t=datetime.datetime.fromisoformat(calendar[h]['interval_start']);temp=9+11*math.sin((t.timetuple().tm_yday-80)/365*2*math.pi)+3*math.sin((t.hour-8)/24*2*math.pi)
                bad='generator/A' if temp<5 else 'generator/B';wrong_bivalence_hours+=q[bad]>1e-9
            for a in row['ahuMoistAirBalances'].values():
                ahu_count+=1;cond+=a['condensateKg'];water+=a['addedWaterKg'];bh+=a['heatingKwh'];bc+=a['coolingKwh']
                if case=='e2-shared-ahu':need(a['heatingKwh']<=.2+1e-8,'coil thermal cap')
                if case=='e2-steam':need(a['steamElectricKwh']<=.2+1e-8 and a['addedWaterKg']<=1+1e-8,'steam power or water limit')
                if case=='e2-evaporative':need(abs(a['steamElectricKwh'])<=1e-9 and a['addedWaterKg']<=.5+1e-8,'evaporative electricity or water limit')
                if case=='e2-wet-reheat':
                    deficit=max(0,a['supplyX']-.009);ahu_reheat_unmet_hours+=a['supplyC']<24-.01
                elif case in ('e2-steam','e2-evaporative'):deficit=max(0,(.007 if case=='e2-steam' else .012)-a['supplyX'])
                else:deficit=0
                ahu_supply_shortfall_hours+=deficit>1e-5;ahu_supply_shortfall_gkg_hours+=deficit*1000
            eq(ch,bh,'hourly AHU heating receipt');eq(cc,bc,'hourly AHU cooling receipt');coil_h+=ch;coil_c+=cc
        eq(cond,result['CondensateKg'],'condensate');eq(water,result['HumidifierWaterKg'],'humidifier water');eq(coil_h,result['CoilHeatingKwh'],'AHU heating');eq(coil_c,result['CoilCoolingKwh'],'AHU cooling');eq(dhw,result['Dhw'],'DHW energy')
        if case in ('e2-shared-ahu','e2-wet-reheat','e2-steam','e2-evaporative'):need(ahu_count==8760 and base['ahu_rows']==9504,'AHU full-year balance coverage')
        if case=='e2-bivalent':need(simultaneous_units==0 and wrong_bivalence_hours==0,'bivalent alternative dispatch violation')
        if case=='e2-dhw-shortage':eq(dhw,result['DeliveredDhwLitres']*1*.001163*35,'equivalent tap litres');eq(result['RequestedDhwLitres'],36500,'authored annual draw')
        if case=='e2-mixed':need(simultaneous>0,'no simultaneous heating/cooling exercised')
        if case=='e2-shortage':need(short>1,'no shortage exercised')
    return base|{'service_audit':'PASS','case_status':result['Status'],'request_shortfall_kwh':short,'delivery_above_request_kwh':above,'simultaneous_heating_cooling_hours':simultaneous,'maximum_generator_transfer_kwh_per_hour':cap_peak,'bivalent_simultaneous_unit_hours':simultaneous_units,'wrong_bivalence_hours':wrong_bivalence_hours,'ahu_supply_humidity_shortfall_hours':ahu_supply_shortfall_hours,'ahu_supply_humidity_shortfall_gkg_hours':ahu_supply_shortfall_gkg_hours,'ahu_reheat_shortfall_hours':ahu_reheat_unmet_hours,'ahu_reporting_balance_count':ahu_count}
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('archives',nargs='+',type=pathlib.Path);args=p.parse_args();failed=False
    for path in args.archives:
        try:print(json.dumps(verify(path)))
        except Exception as e:failed=True;print(json.dumps({'case':path.name,'status':'FAIL','error':str(e)}))
    raise SystemExit(int(failed))
