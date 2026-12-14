#!/usr/bin/env python3
"""Independent audit of accepted annual physical ZIP exports; no solver dependencies."""
import argparse, collections, csv, datetime, io, json, math, pathlib, zipfile, hashlib

def audit(path):
    def eq(a,b,label):
        if not (math.isfinite(a) and math.isfinite(b) and abs(a-b)<=1e-8+1e-10*max(abs(a),abs(b))):
            raise ValueError(f'{label}: {a} != {b}')
    def equal_dict(a,b,label):
        for k in a.keys()|b.keys():eq(a.get(k,0),b.get(k,0),f'{label}: {k}')
    def req(ok,label):
        if not ok:raise ValueError(label)
    with zipfile.ZipFile(path) as z:
        def rows(name):
            with z.open(name) as f:
                yield from csv.DictReader(io.TextIOWrapper(f,encoding='utf-8',newline=''))
        def jsonlines(name):
            with z.open(name) as f:
                for line in f:yield json.loads(line)
        manifest=json.loads(z.read('manifest.json'));summary=json.loads(z.read('summary.json'))
        req(manifest['schema']=='ivancalc.r7h6.physical.v1' and manifest['researchOnly'] and manifest['route']=='R7H6PHYSICAL' and manifest['nationalCompliance']=='Not evaluated','Manifest identity')
        req(all(len(manifest[k])==64 for k in ('snapshotFingerprint','executionFingerprint','acceptedEvidenceFingerprint')),'Manifest digest coverage')
        cal=list(rows('hourly/calendar.csv'));req(len(cal)==9504,'Calendar count')
        starts=[datetime.datetime.fromisoformat(r['interval_start']) for r in cal]
        req(all(int(r['hour'])==i and (r['initialization'].lower()=='true')==(i<744) for i,r in enumerate(cal)),'Calendar hour and initialization identity')
        req(starts[:744]==starts[-744:],'Initialization replay')
        req(all(b-a==datetime.timedelta(hours=1) for a,b in zip(starts[744:],starts[745:])),'Reporting chronology')
        req(starts[744].month==1 and starts[744].day==1 and starts[744].hour==0 and starts[-1].month==12 and starts[-1].day==31 and starts[-1].hour==23,'Reporting year endpoints')
        monthly=collections.defaultdict(float);devices=collections.defaultdict(float);annual=collections.defaultdict(float);init=collections.defaultdict(float);hourly=collections.defaultdict(float)
        for p in rows('hourly/postings.csv'):
            h=int(p['hour']);req(0<=h<9504 and (p['initialization'].lower()=='true')==(h<744),'Posting hour identity')
            q=float(p['signed_kwh']);req(math.isfinite(q),'Finite posting')
            if p['type']!='Carrier':continue
            req(q>=0 and p['from'].startswith('carrier/'),'Purchased carrier sign and owner');k=p['from'][8:];hourly[h,k]+=q
            if h<744:init[k]+=q
            else:
                annual[k]+=q;monthly[starts[h].strftime('%Y-%m'),k]+=q;devices[p['to'],k]+=q
        ledger_count=0;max_node=0;reconstructed_node=0;ledger_carriers=collections.defaultdict(float);ahu_rows=0;max_dry=0;max_vapor=0;max_enthalpy=0
        for h,r in enumerate(jsonlines('hourly/ledger.jsonl')):
            req(r['hourIndex']==h and r['initialization']==(h<744),'Ledger identity')
            max_node=max(max_node,r['maxNodeResidualKwh']);independent=collections.defaultdict(float)
            nodes=collections.defaultdict(float)
            internal=('generator/','circuit/','tank/','pump/','pipe/','terminal/','coil/','fan/','ahu-aux/','steam/','lighting/')
            for p in r['postings']:
                if p['type']=='Carrier':independent[p['from'][8:]]+=p['signedKwh']
                q=p['signedKwh'];sub=p['substep']
                if p['from'].startswith(internal):nodes[sub,p['from']]-=q
                if p['to'].startswith(internal):nodes[sub,p['to']]+=q
            reconstructed_node=max(reconstructed_node,max((abs(v) for v in nodes.values()),default=0))
            equal_dict(independent,r['carrierKwh'],f'Ledger hour {h}')
            for k,v in r['carrierKwh'].items():ledger_carriers[h,k]=v
            for a in r['ahuMoistAirBalances'].values():
                dry=a['outdoorDryKg']+a['returnDryKg']-a['supplyDryKg']-a['exhaustDryKg']
                vapor=a['outdoorDryKg']*a['outdoorX']+a['returnDryKg']*a['returnX']+a['addedWaterKg']-a['supplyDryKg']*a['supplyX']-a['exhaustDryKg']*a['exhaustX']-a['condensateKg']
                energy=a['outdoorKwh']+a['returnKwh']+a['heatingKwh']-a['coolingKwh']+a['feedWaterKwh']+a['steamElectricKwh']+a['supplyFanHeatKwh']-a['supplyKwh']-a['exhaustKwh']-a['condensateKwh']
                max_dry=max(max_dry,abs(dry));max_vapor=max(max_vapor,abs(vapor));max_enthalpy=max(max_enthalpy,abs(energy));ahu_rows+=1
                eq(dry,a['dryAirResidualKg'],'AHU dry air');eq(vapor,a['vaporResidualKg'],'AHU water');eq(energy,a['energyResidualKwh'],'AHU enthalpy')
            ledger_count+=1
        equal_dict(hourly,ledger_carriers,'CSV/JSONL posting totals by hour')
        req(ledger_count==9504 and max_node<1e-7 and reconstructed_node<1e-7,'Ledger coverage/residual')
        req(max_dry<=1e-6 and max_vapor<=1e-7 and max_enthalpy<=1e-7,'AHU conservation')
        thermal_count=0;thermal_max=0;annual_thermal_residual=0
        for h,row in enumerate(jsonlines('hourly/thermal.jsonl')):
            req(row['hour']==h and row['initialization']==(h<744),'Thermal hour identity')
            residual=row['state']['hourEnergyBalanceResidualJoules'];req(math.isfinite(residual),'Finite thermal residual')
            thermal_max=max(thermal_max,abs(residual));thermal_count+=1
            if h>=744:annual_thermal_residual+=residual
        req(thermal_count==9504 and thermal_max<1e-3,'Thermal coverage/residual');trial_max=summary['maximumThermalResidualJoules'];req(math.isfinite(trial_max) and thermal_max<=trial_max+1e-10 and trial_max<1e-3,'Accepted thermal residual must be bounded by maximum over all coupled trials')
        equal_dict(monthly,{(r['source_month'],r['carrier']):float(r['kwh']) for r in rows('reporting/monthly_carriers.csv')},'Monthly CSV')
        equal_dict(devices,{(r['device'],r['carrier']):float(r['kwh']) for r in rows('reporting/device_carriers.csv')},'Device CSV')
        for name,data in [('reporting',annual),('initialization',init),('all',{k:annual[k]+init[k] for k in annual.keys()|init.keys()})]:equal_dict(data,{r['carrier']:r['kwh'] for r in summary[name]},name)
        eq(max_node,summary['maximumLedgerResidualKwh'],'Maximum node residual')
        req(summary['maximumThermalResidualJoules']<1e-3,'Thermal residual')
        req(summary['acceptedHours']==9504 and summary['initializationHours']==744 and summary['reportingHours']==8760,'Summary hours')
    return {'case':path.name,'status':'PASS','reporting_kwh':sum(annual.values()),'initialization_kwh':sum(init.values()),'maximum_ledger_residual_kwh':max_node,'independently_reconstructed_node_residual_kwh':reconstructed_node,'max_thermal_residual_j':thermal_max,'max_trial_thermal_residual_j':trial_max,'annual_signed_thermal_residual_j':annual_thermal_residual,'ahu_rows':ahu_rows,'ahu_max_dry_air_residual_kg':max_dry,'ahu_max_water_residual_kg':max_vapor,'ahu_max_enthalpy_residual_kwh':max_enthalpy,'sha256':hashlib.file_digest(path.open('rb'),'sha256').hexdigest()}

if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('archives',nargs='+',type=pathlib.Path);args=parser.parse_args();failed=False
    for p in args.archives:
        try:print(json.dumps(audit(p)))
        except Exception as e:failed=True;print(json.dumps({'case':p.name,'status':'FAIL','error':str(e)}))
    raise SystemExit(int(failed))
