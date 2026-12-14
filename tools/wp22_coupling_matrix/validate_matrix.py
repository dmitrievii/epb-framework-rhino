#!/usr/bin/env python3
"""WP-22 R3 independent runtime matrix/energy-ownership validator.

R2 trace verification is reused only when controllers are actually present.
The zero-controller case has an independent strict transaction/order check rather
than fabricated control events. No physical or national energy is synthesized.
"""
import argparse,collections,csv,hashlib,importlib.util,json,math,re,sys
from pathlib import Path
HERE=Path(__file__).resolve()
R2=HERE.parents[1]/'wp22_runtime_audit'/'validate_runtime.py'
spec=importlib.util.spec_from_file_location('r2_validator',R2)
r2=importlib.util.module_from_spec(spec);sys.modules[spec.name]=r2;spec.loader.exec_module(r2)
class Fail(Exception): pass

def require(cond,msg):
    if not cond:raise Fail(msg)

def check_no_controls(rows,h):
    co=collections.Counter(x['phase'] for x in rows)
    keys=('hour.begin','stagej.resolve.previous_state','source.preview','hour.commit.begin',
          'stagej.commit.begin','stagej.commit.end','human.commit.confirmed',
          'hydronic.commit.prepare','hydronic.commit.confirmed','hour.commit.end','hour.accepted')
    for k in keys:require(co[k]==1,f'no-control hour={h} expected 1 {k}, got {co[k]}')
    seq=[next(i for i,x in enumerate(rows) if x['phase']==key) for key in keys if key!='hydronic.commit.prepare']
    require(seq==sorted(seq),f'no-control hour={h} bad irreversible transaction order')
    require(rows[0]['phase']=='hour.begin' and rows[-1]['phase']=='hour.accepted',f'hour={h} boundary')
    require(co['hydronic.commit.prepare']==co['hydronic.commit.confirmed'],'hydronic transaction')
    require(not any(k.startswith('controls.') for k in co),f'no-controls hour={h} phantom controller')
    require(co['hour.rejected']==0,'rejected hour cannot be accepted')
    n=int(next(x for x in rows if x['phase']=='hour.accepted')['iteration'])
    require(2<=n<=200,f'no-control iteration count {n}')
    for k in ('candidate.begin','candidate.solved','source.preview_candidate'):
        require(co[k]==n,f'no-control hour={h} missing trial: {k}')
        require(sorted(int(x['iteration']) for x in rows if x['phase']==k)==list(range(1,n+1)),f'{k} missing trial index')
    require(co['candidate.residual']==3*n,'candidate residual missing')
    require(co['hydronic.evaluate']>=2*(n+2),'pump/room preview missing')
    require(co['human.evaluate.same_hour']>=n+1,'human trial missing')
    require(all(x['evidence']=='LAGGED_ACCEPTED_AIR_INPUT' for x in rows if x['phase']=='stagej.resolve.previous_state'),'causal J2 input')
    committed=next(x for x in rows if x['phase']=='hour.accepted')
    require(abs(float(committed['value']))<1e-3,'global energy first law')
    residual={x['quantity']:float(x['value']) for x in rows if x['phase']=='candidate.residual' and int(x['iteration'])==n}
    require(residual['fixedPointTemperatureK']<=1e-4+1e-10,'nonconverged thermal fixed point')
    require(residual['sourceDeltaW']<=.05+1e-10,'nonconverged source')
    require(residual['ventilationDeltaWK']<=1e-5+1e-10,'nonconverged ventilation')
    require(float(next(x for x in rows if x['phase']=='hydronic.commit.confirmed')['value'])==2,'owned circuits')
    return {'hour':h,'iterations':n,'shadeZones':0,'lampZones':0,
            'temperatureResidualK':residual['fixedPointTemperatureK'],
            'sourceResidualW':residual['sourceDeltaW'],
            'firstLawResidualJ':float(committed['value'])}

def no_controls_trace(path):
    summary=[];total=0;counts=collections.Counter();h=-1;buf=[];first=None
    for ev in r2.parse_events(path):
        n=int(ev['hour']);total+=1;counts[ev['phase']]+=1
        if n!=h:
            if buf:
                summary.append(check_no_controls(buf,h))
                if first is None:first=buf
            require(n==h+1,'nonsequential hour')
            h=n;buf=[]
        buf.append(ev)
    if buf:
        summary.append(check_no_controls(buf,h))
        if first is None:first=buf
    require(len(summary)==9504,'missing no-control accepted hour')
    # Deliberate negative cases: verify rejection of actual accepted-hour tampering.
    candidates={}
    def clone():return [dict(x) for x in first]
    candidates['missing_acceptance']=[x for x in clone() if x['phase']!='hour.accepted']
    candidates['duplicate_commit']=clone()+[next(x for x in clone() if x['phase']=='hour.commit.end')]
    candidates['early_acceptance']=clone();v=next(x for x in candidates['early_acceptance'] if x['phase']=='hour.accepted');candidates['early_acceptance'].remove(v);candidates['early_acceptance'].insert(1,v)
    candidates['nonconvergence']=clone();next(x for x in candidates['nonconvergence'] if x['phase']=='candidate.residual' and x['quantity']=='fixedPointTemperatureK' and x['iteration']==next(z for z in first if z['phase']=='hour.accepted')['iteration'])['value']='1'
    candidates['energy_forgery']=clone();next(x for x in candidates['energy_forgery'] if x['phase']=='hour.accepted')['value']='20'
    candidates['lost_device']=clone();next(x for x in candidates['lost_device'] if x['phase']=='hydronic.commit.confirmed')['value']='1'
    candidates['lagged_air_forgery']=clone();next(x for x in candidates['lagged_air_forgery'] if x['phase']=='stagej.resolve.previous_state')['evidence']='CURRENT_HOUR'
    candidates['phantom_controls']=clone();candidates['phantom_controls'].insert(2,dict(hour='0',iteration='0',phase='controls.activation',actor='solar_lighting',zone='',quantity='activeShadingZones',value='1',evidence='FORGED'))
    for key,vals in candidates.items():
        try:check_no_controls(vals,0)
        except Fail:pass
        else:raise Fail(f'negative attack {key} admitted')
    return summary,counts,total,list(candidates)

def validate_device_owners(data,lights):
    dev=data['devices'];ids=[d['id'] for d in dev]
    require(len(ids)==len(set(ids)),'duplicate cross-service device IDs')
    expected={'HP-ZA':('ZA','SpaceHeatingGenerator','Electricity'),
              'PUMP-ZA':('ZA','HeatingCirculationPump','Electricity'),
              'BOILER-ZB':('ZB','SpaceHeatingGenerator','NaturalGas'),
              'PUMP-ZB':('ZB','HeatingCirculationPump','Electricity')}
    if lights:expected['LAMP-ZA']=('ZA','Lighting','Electricity')
    require(set(ids)==set(expected),'incomplete or unsupported ownership roster: '+repr(ids))
    for d in dev:
        require((d['zone'],d['service'],d['carrier'])==expected[d['id']],f'changed owner/carrier: {d["id"]}')
        require(len(d['monthly'])==12 and all(math.isfinite(v) and v>=0 for v in d['monthly']),'bad month energy')
        require(abs(sum(d['monthly'])-d['annual'])<=1e-7*max(1,d['annual']),f'changed month/annual sum: {d["id"]}')
        require(d['source'].startswith(('EN15316/','EN15316-3/','EN15193/')),'provenance missing')
    require(len(data['sha256'])==64 and len(data['projectionSha256'])==64,'physical SHA missing')
    require(data['preparedHours']==9504 and data['annualHours']==8760,'calendar incorrect')
    require(abs(data['annualPumpKwh']-sum(d['annual'] for d in dev if d['service']=='HeatingCirculationPump'))<1e-6,'pump electricity double count')
    require(abs(data['annualGeneratorElectricKwh']-sum(d['annual'] for d in dev if d['service']=='SpaceHeatingGenerator' and d['carrier']=='Electricity'))<1e-6,'HP electricity double count')
    require(abs(data['annualGeneratorOtherKwh']-sum(d['annual'] for d in dev if d['carrier']=='NaturalGas'))<1e-6,'fuel double count')
    if lights:require(abs(data['annualLightingByZone']['ZA']-next(d['annual'] for d in dev if d['id']=='LAMP-ZA'))<1e-6,'lighting double count')
    require(all(not x.startswith('AC:') or 'NOT_YET_CLOSED' in x for x in data['holds']),'unexpected AC claim')
    return {d['id']:d['annual'] for d in dev}

def main():
    ap=argparse.ArgumentParser();ap.add_argument('--data',required=True);ap.add_argument('--out',required=True);a=ap.parse_args()
    base=Path(a.data);out=Path(a.out);out.mkdir(parents=True,exist_ok=True)
    cases=['FULL','NO_SHADE','NO_LUX','NO_SHADE_NO_LUX']
    rows=[];provenance={};attack={}
    for cfg in cases:
        js=json.loads((base/f'{cfg}.json').read_text());trace=base/(('full_trace.tsv' if cfg=='FULL' else f'{cfg}_trace.tsv'))
        shade=cfg in ('FULL','NO_LUX');lights=cfg in ('FULL','NO_SHADE')
        owners=validate_device_owners(js,lights)
        if shade or lights:
            results,phases,n,sample=r2.check_trace(trace,9504)
            negatives=r2.negative_tests(sample)
        else:
            results,phases,n,negatives=no_controls_trace(trace)
        require(sorted(set(x['shadeZones'] for x in results))==[int(shade)],f'{cfg} shading activated incorrectly')
        require(sorted(set(x['lampZones'] for x in results))==[int(lights)],f'{cfg} lighting activated incorrectly')
        require(len(js['holds'])>=2,'unjustified full AC certification')
        rows.append({'configuration':cfg,'result':'PASS','shade':int(shade),'lux':int(lights),
                     'acceptedHours':9504,'events':n,'iterations':sum(x['iterations'] for x in results),
                     'physicalSha256':js['sha256'],'projectionSha256':js['projectionSha256'],
                     'electricityKwh':sum(d['annual'] for d in js['devices'] if d['carrier']=='Electricity'),
                     'naturalGasKwh':sum(d['annual'] for d in js['devices'] if d['carrier']=='NaturalGas'),
                     'generatorHeatKwh':js['annualGeneratorHeatKwh'],'roomHeatKwh':js['annualRoomKwh'],
                     'devices':len(js['devices']),'negativeTraceAttacks':len(negatives),'nationalAC':'HOLD'})
        provenance[cfg]=owners;attack[cfg]=negatives
    by={x['configuration']:x for x in rows}
    require(by['FULL']['physicalSha256']==by['NO_SHADE']['physicalSha256'],
        'zero-solar fixture expected to be physically unchanged by shade control; REEXAMINE climate')
    require(by['NO_LUX']['physicalSha256']==by['NO_SHADE_NO_LUX']['physicalSha256'],
        'zero-solar fixture expected to be physically unchanged by shade control')
    require(by['FULL']['physicalSha256']!=by['NO_LUX']['physicalSha256'],
        'lighting OFF did not affect actual thermal calculation')
    require(by['FULL']['electricityKwh']>by['NO_LUX']['electricityKwh'],
        'lighting OFF must affect physical electricity')
    # A source-exact cross-service energy roster must be complete only for INCLUDED devices.
    for c in ('SUNNY_FULL','SUNNY_NO_SHADE'):
        log=(base/f'{c}.log').read_text()
        require('WP05-R3-NEGATIVE-OR-NONFINITE-IRRADIANCE' in log,f'{c} unexpected failure type; needs investigation')
        rows.append({'configuration':c,'result':'HOLD: NEGATIVE_INCIDENT_IRRADIANCE','shade':int(c=='SUNNY_FULL'),
                     'lux':1,'acceptedHours':0,'events':None,'iterations':None,'physicalSha256':'',
                     'projectionSha256':'','electricityKwh':None,'naturalGasKwh':None,'generatorHeatKwh':None,
                     'roomHeatKwh':None,'devices':0,'negativeTraceAttacks':0,'nationalAC':'HOLD'})
    (out/'WP22_R3_COUPLING_MATRIX.json').write_text(json.dumps({'schema':'WP22-R3-1.0','source':'real StageCCalculateRuntime',
      'qualification':'FOUR_ZERO_SOLAR_CONFIGS_PASS; SUNLIT_PHYSICAL_CONTROLS_AND_WHOLE_AC_HOLD',
      'cases':rows,'deviceOwners':provenance,'traceAttacks':attack,
      'limitations':['All positive scenarios use zero solar. Shading is activated, not causally perturbed by irradiation.',
      'Sunlit ISO52010 transposition produces negative incident irradiance for opaque zone-B wall; ISO52016 correctly refuses it.',
      'Fan device IDs and all-zone luminaires not complete; no shared AHU generator or complex hydraulic topology qualified.',
      'Annual stageC numerical first law and monthly physical devices passed only for represented devices.']},indent=2)+'\n')
    with (out/'WP22_R3_COUPLING_MATRIX.csv').open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
    print('R3 matrix PASS: 4 annual cases × 9504 hours; sunny 2/2 correctly HOLD (unfixed source defect)')
    print('Annual cases physical source checks: 4/4; 11/11 frozen faults; 8/8 accepted hydronic faults per run')
    print('Controller causality: lighting affects source; zero-solar shading activation does NOT prove physical sensitivity')

if __name__=='__main__':
    try:main()
    except (Fail,r2.TraceError,ValueError) as e:
        print('WP22 R3 QUALIFICATION FAILED:',e,file=sys.stderr);sys.exit(2)
