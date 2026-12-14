#!/usr/bin/env python3
"""Independent extension of E2 accepted-hour audit, with per-substep competition
and common envelope/lighting/thermal state checks. No ideal-load equivalence claimed."""
import argparse, collections, json, math, pathlib, zipfile, sys, csv, io, datetime
from AUDIT_R7H6_E2_SERVICE import verify

def audit(path):
    base=verify(path)
    result=json.loads(path.with_name(path.name.replace('.physical.zip','.json')).read_text())
    case=result['Case']
    def need(ok,msg):
        if not ok:raise ValueError(msg)
    def eq(a,b,msg):need(math.isfinite(a) and math.isfinite(b) and abs(a-b)<=1e-7+1e-9*max(abs(a),abs(b)),f'{msg}: {a} != {b}')
    need(result['Status']=='PASS','native case not PASS')
    counts=collections.Counter(); sums=collections.defaultdict(float); peak=0; state_counts=collections.Counter(); last_regime=None
    with zipfile.ZipFile(path) as z:
        def rows(n):
            with z.open(n) as f:
                for line in f:yield json.loads(line)
        thermal={r['hour']:r['state'] for r in rows('hourly/thermal.jsonl') if not r['initialization']}
        for t in thermal.values():
            counts['building_any_installed_setpoint_unmet_hours']+=any((result['Service'][z]['HeatingInstalled'] and t['unmetHeatingSetpointKelvin'][z]>.01) or (result['Service'][z]['CoolingInstalled'] and t['unmetCoolingSetpointKelvin'][z]>.01) for z in result['Service'])
        with z.open('hourly/calendar.csv') as f:calendar=list(csv.DictReader(io.TextIOWrapper(f,encoding='utf8',newline='')))
        for row in rows('hourly/ledger.jsonl'):
            if row['initialization']:continue
            by_step=collections.defaultdict(lambda:collections.defaultdict(float)); terminal_by_step=collections.defaultdict(float); discharge_by_step=collections.defaultdict(float)
            for p in row['postings']:
                if p['type']=='GeneratorTransfer':
                    by_step[p['substep']][p['to']]+=abs(p['signedKwh'])
                if p['type']=='StorageDischarge':
                    sums['buffer_discharge_kwh']+=abs(p['signedKwh']);discharge_by_step[p['substep']]+=abs(p['signedKwh'])
                if p['type']=='TerminalDelivery':terminal_by_step[p['substep']]+=max(0,p['signedKwh'])
            for s,q in by_step.items():
                if case in ('e2b-buffer-coil','e2b-dhw-coil'):
                    cap=.8*.25 if case=='e2b-buffer-coil' else 4*.5
                    need(s>=0 and sum(q.values())<=cap+1e-8,'shared substep capacity violation')
                    peak=max(peak,sum(q.values())/(.25 if case=='e2b-buffer-coil' else .5));counts['capacity_saturated_substeps']+=abs(sum(q.values())-cap)<1e-8
                    tank='tank/ST' if case=='e2b-buffer-coil' else 'tank/D1'
                    sums['storage_charge_kwh']+=q[tank];overlap=q[tank]>1e-6 and q['coil/AH-H']>1e-6;counts['competing_substeps']+=overlap
                    if case=='e2b-buffer-coil':
                        counts['three_way_substeps']+=overlap and terminal_by_step[s]>1e-6 and discharge_by_step[s]>1e-6
                        counts['competing_saturated_substeps']+=overlap and abs(sum(q.values())-cap)<1e-8
            for a in row['ahuMoistAirBalances'].values():
                counts['ahu_hours']+=1
                if case=='e2b-changeover':
                    wet=a['condensateKg']>1e-6;dry=a['coolingKwh']>1e-6 and a['condensateKg']<1e-9
                    counts['wet_hours']+=wet;counts['dry_hours']+=dry
                    if wet or dry:
                        regime='wet' if wet else 'dry';counts['changeovers']+=last_regime is not None and regime!=last_regime;last_regime=regime
                    if dry:need(a['heatingKwh']<1e-8,'reheat during dry operation')
                    if wet:counts['wet_reheat_hours']+=a['heatingKwh']>1e-6
                if case=='e2b-rh':
                    passive=a['mixedC']+a['supplyFanHeatKwh']/(a['supplyDryKg']*(.000279+a['mixedX']*1.86/3600))
                    if a['condensateKg']>1e-6 and a['mixedX']<=.014 and passive<=40:counts['humidity_only_cooling_hours']+=1
                if case in ('e2b-changeover','e2b-rh'):
                    counts['reheat_temperature_unmet_hours']+=a['condensateKg']>1e-6 and abs(a['supplyC']-24)>.01
                    sums['condensate_kg']+=a['condensateKg']
        if case in ('e2b-buffer-coil','e2b-dhw-coil'):
            need(counts['competing_substeps']>0,'no overlapping storage/coil allocation')
            need(base['ahu_rows']==9504,'AHU coverage')
            if case=='e2b-dhw-coil':eq(result['Dhw'],result['DeliveredDhwLitres']*.001163*35,'DHW equivalent tap litres')
        if case=='e2b-changeover':need(counts['dry_hours']>0 and counts['wet_reheat_hours']>0 and counts['changeovers']>0 and base['ahu_rows']==9504,'changeover coverage')
        if case=='e2b-rh':need(sums['condensate_kg']>0 and base['ahu_rows']==9504 and counts['humidity_only_cooling_hours']>0,'humidity-only control coverage')
        if case=='e2b-envelope':
            lighting={r['hour']:r for r in rows('hourly/lighting.jsonl') if not r['initialization']};envelope={r['hour']:r for r in rows('hourly/envelope.jsonl') if r['hour']>=744}
            need(lighting.keys()==envelope.keys()==thermal.keys(),'envelope/lighting/thermal hour coverage')
            for h,e in envelope.items():
                state=e['states']['WIN:O1'];l=lighting[h];t=thermal[h];sid=state['stateId'];state_counts[sid]+=1
                need(l['daylightSourceId']=='MODEL:D2C:WIN:O1:'+sid,'different daylight and thermal state owner')
                eq(t['solarGainsWatts']['Z1'],e['solarWatts'],'accepted solar heat')
                g=state['totalSolarEnergyTransmittance'];tau=state['daylightTransmittance'];clock=datetime.datetime.fromisoformat(calendar[h]['interval_start']);irr=500 if 8<=clock.hour<17 else 0;eq(e['solarWatts'],4*g*irr,'independent incident-plane solar heat');lux=min(115*irr,.02*tau*115*irr)
                eq(l['daylightLux'],lux,'state-derived desk lux')
                need(0<=l['powerFraction']<=1,'invalid lighting power')
                counts['illuminance_unmet_hours']+=l['daylightLux']+l['artificialLux']<499.99
                sums['lighting_kwh']+=l['energy']['totalElectricalEnergyKwh']
            need(len(state_counts)>1,'no adaptive state changes');eq(sums['lighting_kwh'],result['Lighting'],'lighting ledger')
        comfort=collections.defaultdict(collections.Counter)
        for r in rows('hourly/comfort.jsonl'):
            if r['hour']<744:continue
            c=comfort[r['zoneId']];c['records']+=1
            if r['wholeBody'] is not None:
                c['pmv_evaluated']+=1;c['outside_pmv_0_5']+=abs(r['wholeBody']['pmv'])>.5
            else:c['not_evaluated']+=1
            if case=='e2b-rh' and r['zoneId']=='Z1' and r['relativeHumidityPercent'] is not None:
                rh=r['relativeHumidityPercent'];need(0<=rh<=100.000001 and r['humiditySourceId']=='MODEL:R7H6:ACCEPTED-STAGE-J2','actual native RH source');counts['zone_rh_evaluated_hours']+=1;counts['zone_rh_above_40_1_percent_hours']+=rh>40.1;sums['zone_rh_excess_percent_hours']+=max(0,rh-40);sums['zone_rh_percent_sum']+=rh
        if case=='e2b-rh':need(counts['zone_rh_evaluated_hours']>0,'zone humidity not observed')
        if case=='e2b-envelope':need(sum(c['records'] for c in comfort.values())==17520,'comfort coverage')
    return base|{'interaction_audit':'PASS','counts':dict(counts),'sums':dict(sums),'maximum_shared_generator_kw':peak,'envelope_state_hours':dict(state_counts),'comfort':{k:dict(v) for k,v in comfort.items()}}
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('archives',nargs='+',type=pathlib.Path);args=p.parse_args();failed=False
    for path in args.archives:
        try:print(json.dumps(audit(path)),flush=True)
        except Exception as e:failed=True;print(json.dumps({'case':path.name,'status':'FAIL','error':str(e)}),flush=True)
    raise SystemExit(int(failed))
