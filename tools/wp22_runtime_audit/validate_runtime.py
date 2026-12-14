#!/usr/bin/env python3
"""WP-22 R2: validate observed native Stage-C hour transactions.

No thermodynamic value is manufactured here. Static physical dependency edges
are marked active only when relevant *actual* producer receipts occur. The
observed feature subset is NOT proof of arbitrary simultaneous opt-in modes.
"""
import argparse,collections,csv,hashlib,json,math,statistics,sys
from dataclasses import dataclass
from pathlib import Path

REQUIRED=('hour.begin','source.preview','hour.commit.begin','stagej.resolve.previous_state',
          'stagej.commit.begin','stagej.commit.end','human.commit.confirmed',
          'controls.commit.confirmed','hydronic.commit.prepare','hydronic.commit.confirmed',
          'hour.commit.end','hour.accepted')
ITER=('candidate.begin','candidate.solved','source.preview_candidate')
ACTOR={'hydronic.commit.confirmed':'hydronic','human.commit.confirmed':'human_j2',
       'controls.commit.confirmed':'solar_lighting','stagej.commit.end':'stagej'}
class TraceError(Exception):pass

def ensure(condition, message):
    if not condition: raise TraceError(message)

def check_hour(rows,h,strict=True):
    count=collections.Counter(x['phase'] for x in rows)
    for key in REQUIRED:ensure(count[key]==1,f'hour={h}: {key} count={count[key]}')
    for key in ACTOR:ensure(next(x for x in rows if x['phase']==key)['actor']==ACTOR[key],f'hour={h}: actor {key}')
    positions={p:next(i for i,x in enumerate(rows) if x['phase']==p) for p in REQUIRED}
    sequence=['hour.begin','stagej.resolve.previous_state','source.preview','hour.commit.begin',
              'stagej.commit.begin','stagej.commit.end','human.commit.confirmed',
              'controls.commit.confirmed','hydronic.commit.confirmed','hour.commit.end','hour.accepted']
    ensure(all(positions[a]<positions[b] for a,b in zip(sequence,sequence[1:])),f'hour={h}: irreversible commit ordering')
    ensure(positions['hydronic.commit.prepare']<positions['hydronic.commit.confirmed'],f'hour={h}: hydronic prepare after commit')
    ensure(not count['hour.rejected'],f'hour={h}: solver rejected hour')
    committed=next(x for x in rows if x['phase']=='hour.accepted')
    n=int(committed['iteration'])
    ensure(n>=2,f'hour={h}: expected iterative mode, got {n}')
    for p in ITER:ensure(count[p]==n,f'hour={h}: {p} mismatch {count[p]} vs {n}')
    for p in ITER:
        observed=sorted(int(x['iteration']) for x in rows if x['phase']==p)
        ensure(observed==list(range(1,n+1)),f'hour={h}: {p} missing/repeated candidate')
    ensure(count['candidate.residual']==3*n,f'hour={h}: missing residual components')
    ensure(count['hydronic.evaluate']>=2*(n+2),f'hour={h}: no hydronic preview in every trial')
    ensure(count['human.evaluate.same_hour']>=n+1,f'hour={h}: no human provisional preview')
    ensure(count['controls.overlay.same_hour']>=n+1,f'hour={h}: no provisional controls')
    ensure(count['stagej.resolve.previous_state']==1,f'hour={h}: stageJ re-evaluated on candidate')
    ensure(float(committed['value'])<=1e-3 and float(committed['value'])>=-1e-3,f'hour={h}: accepted first law violated')
    ensure(all(x['evidence']=='LAGGED_ACCEPTED_AIR_INPUT' for x in rows if x['phase']=='stagej.resolve.previous_state'),f'hour={h}: J stage temporal label changed')
    last=lambda name:next(x for x in rows if x['phase']=='candidate.residual' and x['quantity']==name and int(x['iteration'])==n)
    fp=float(last('fixedPointTemperatureK')['value']);sw=float(last('sourceDeltaW')['value']);vh=float(last('ventilationDeltaWK')['value'])
    ensure(all(math.isfinite(x) for x in (fp,sw,vh)),f'hour={h}: nonfinite final residual')
    ensure(fp<=1e-4+1e-10,f'hour={h}: temperature convergence violated, value={fp}')
    ensure(sw<=.05+1e-10,f'hour={h}: source convergence violated, value={sw}')
    ensure(vh<=1e-5+1e-10,f'hour={h}: ventilation convergence violated, value={vh}')
    for x in rows:
        if x['phase'] in ('hour.accepted','candidate.solved'):
            ensure(math.isfinite(float(x['value'])),f'hour={h}: nonfinite accepted energy')
    ensure(float(next(x for x in rows if x['phase']=='hydronic.commit.confirmed')['value'])==2,
           f'hour={h}: two circuits not owned exactly once')
    shade={float(x['value']) for x in rows if x['phase']=='controls.activation' and x['quantity']=='activeShadingZones'}
    lamp={float(x['value']) for x in rows if x['phase']=='controls.activation' and x['quantity']=='activeLightingZones'}
    ensure(len(shade)==1 and len(lamp)==1,f'hour={h}: unstable active control roster')
    return {'hour':h,'iterations':n,'temperatureResidualK':fp,'sourceResidualW':sw,'ventilationResidualWK':vh,
            'shadeZones':int(next(iter(shade))),'lampZones':int(next(iter(lamp))),
            'hydronicEvaluations':count['hydronic.evaluate'],'pumpPreviews':count['hydronic.pump.preview'],
            'emitterPreviews':count['hydronic.emitter.preview'],
            'generatorPreviews':count['hydronic.generator.preview'],
            'firstLawResidualJ':float(committed['value']),'events':len(rows)}

def parse_events(path):
    with open(path,encoding='utf-8',newline='') as f:
        reader=csv.DictReader(f,delimiter='\t')
        ensure(tuple(reader.fieldnames or [])==('hour','iteration','phase','actor','zone','quantity','value','evidence'),'invalid trace header')
        for row in reader:
            yield row

def check_trace(path,expected):
    h=-1;buf=[];summaries=[];phaseCounts=collections.Counter();n=0;sample=None
    for x in parse_events(path):
        hour=int(x['hour']); n+=1;phaseCounts[x['phase']]+=1
        if hour!=h:
            if buf:
                summaries.append(check_hour(buf,h))
                if sample is None:sample=buf
            ensure(hour==h+1,f'nonconsecutive hour: {h} to {hour}')
            h=hour;buf=[]
        buf.append(x)
    if buf:
        summaries.append(check_hour(buf,h))
        if sample is None:sample=buf
    ensure(len(summaries)==expected,f'expected {expected} accepted hours, got {len(summaries)}')
    return summaries,phaseCounts,n,sample

def negative_tests(example):
    # Mutations of a REAL observed hour; the verifier must refuse each case.
    def cloned():return [dict(e) for e in example]
    cases={}
    cases['missing_acceptance']=[x for x in cloned() if x['phase']!='hour.accepted']
    cases['duplicate_commit']=cloned()+[next(x for x in cloned() if x['phase']=='hour.commit.end')]
    cases['missing_preview']=[x for x in cloned() if x['phase']!='source.preview']
    a=cloned(); v=next(x for x in a if x['phase']=='hour.accepted');a.remove(v);a.insert(1,v);cases['early_acceptance']=a
    a=cloned();v=next(x for x in a if x['phase']=='candidate.residual' and x['quantity']=='fixedPointTemperatureK' and x['iteration']==next(z for z in a if z['phase']=='hour.accepted')['iteration']);v['value']='1';cases['temperature_overshoot']=a
    a=cloned();v=next(x for x in a if x['phase']=='hour.accepted');v['value']='5.0';cases['first_law_tampering']=a
    a=cloned();v=next(x for x in a if x['phase']=='hydronic.commit.confirmed');v['value']='1';cases['missing_hydronic_device']=a
    a=cloned();v=next(x for x in a if x['phase']=='stagej.resolve.previous_state');v['evidence']='SAME_HOUR_REEVALUATION';cases['lagged_semantics_tampering']=a
    a=cloned();v=next(x for x in a if x['phase']=='controls.activation' and x['quantity']=='activeShadingZones');v['value']='4';cases['unstable_controller_roster']=a
    outcomes={}
    for name,rows in cases.items():
        try:check_hour(rows,0)
        except TraceError as e: outcomes[name]='PASS: '+str(e)
        else: raise TraceError('negative test erroneously admitted: '+name)
    return outcomes

def observed_graph(source_graph, summary, counts):
    original=json.loads(Path(source_graph).read_text(encoding='utf-8'))
    enabled={'core','coupled_candidate_iteration','shared_interzone','stage_J'}
    if counts['hydronic.evaluate'] and counts['hydronic.commit.confirmed']:enabled.add('hydronic_R2C')
    if counts['human.evaluate.same_hour'] and counts['human.commit.confirmed']:enabled.add('human_J2')
    if counts['controls.overlay.same_hour'] and counts['controls.commit.confirmed']:
        if any(r['lampZones']>0 or r['shadeZones']>0 for r in summary): enabled.add('solar_lighting_controls')
    active=[]
    for e in original['edges']:
        if e['feature'] in enabled:active.append({**e,'runtime_mode_observed':True,'runtime_edge_proven':False})
    try:
        import networkx as nx
        g=nx.DiGraph()
        for e in active:
            if e['temporal']=='same_hour':g.add_edge(e['source'],e['target'])
        scc=sorted([sorted(comp) for comp in nx.strongly_connected_components(g) if len(comp)>1],key=lambda a:-len(a))
    except ImportError:
        scc=[]
    return {'schema':'WP22-R2-activated-physical-dependency-graph-1.0',
            'source_graph':str(Path(source_graph).name),
            'qualification':'RUNTIME_ACTIVATION_AND_TRANSACTION_OBSERVED; NOT FULL ALL-MODES OR METHOD VALIDATION',
            'observed_features':sorted(enabled),'observed_shading_zones':sorted(set(r['shadeZones'] for r in summary)),
            'observed_lighting_zones':sorted(set(r['lampZones'] for r in summary)),
            'nodes':original['nodes'],'edges':active,'candidate_same_hour_scc':scc,
            'warning':'SCC uses source-qualified edges filtered by observed provider activation, NOT runtime-traced per-variable physical edges. Lagged state excluded.'}

def main():
    ap=argparse.ArgumentParser();ap.add_argument('--trace',required=True);ap.add_argument('--static',required=True);ap.add_argument('--out',required=True);ap.add_argument('--hours',type=int,default=9504);ap.add_argument('--initialization',type=int,default=744)
    a=ap.parse_args();o=Path(a.out);o.mkdir(parents=True,exist_ok=True)
    summary,counts,n,sample=check_trace(a.trace,a.hours)
    negatives=negative_tests(sample)
    graph=observed_graph(a.static,summary,counts)
    r={'campaign':'WP22_R2_NATIVE_ANNUAL_COUPLED_STAGE_C','qualification':'OBSERVED_SUBSET_PASS; FULL_ALL_MODES_AND_NATIONAL_AC_HOLD',
       'hours':a.hours,'initialization_hours':a.initialization,'annual_hours':a.hours-a.initialization,
       'event_count':n,'sha256_trace':hashlib.sha256(Path(a.trace).read_bytes()).hexdigest(),
       'source_event_counts':dict(sorted(counts.items())),
       'coupled_iterations':sum(r['iterations'] for r in summary),'min_iterations':min(r['iterations'] for r in summary),
       'max_iterations':max(r['iterations'] for r in summary),
       'maximum_final_temperature_residual_K':max(r['temperatureResidualK'] for r in summary),
       'maximum_final_source_residual_W':max(r['sourceResidualW'] for r in summary),
       'maximum_final_ventilation_residual_WK':max(r['ventilationResidualWK'] for r in summary),
       'maximum_absolute_hourly_energy_residual_J':max(abs(r['firstLawResidualJ']) for r in summary),
       'active_shading_zones':sorted(set(r['shadeZones'] for r in summary)),
       'active_lighting_zones':sorted(set(r['lampZones'] for r in summary)),
       'negative_tests':negatives,'conditional_scc_sizes':[len(s) for s in graph['candidate_same_hour_scc']]}
    (o/'WP22_R2_RUNTIME_SUMMARY.json').write_text(json.dumps(r,ensure_ascii=False,indent=2)+'\n')
    (o/'WP22_R2_ACTIVE_GRAPH.json').write_text(json.dumps(graph,ensure_ascii=False,indent=2)+'\n')
    with (o/'WP22_R2_HOURLY_ITERATIONS.csv').open('w',newline='') as f:
        w=csv.DictWriter(f,summary[0].keys());w.writeheader();w.writerows(summary)
    (o/'WP22_R2_NEGATIVE_TESTS.json').write_text(json.dumps(negatives,ensure_ascii=False,indent=2)+'\n')
    print(f'WP22 R2 YEARLY RUNTIME: PASS hours={len(summary)}, events={n}, candidate_iterations={r["coupled_iterations"]}, negative={len(negatives)}/{len(negatives)}')
    print(f'Observed shading zones={r["active_shading_zones"]}, lighting zones={r["active_lighting_zones"]}; SCC sizes={r["conditional_scc_sizes"]}')
    print(f'Max final FP={r["maximum_final_temperature_residual_K"]:.8g} K, source={r["maximum_final_source_residual_W"]:.8g} W')

if __name__=='__main__':
    try:main()
    except TraceError as exc:
        print('WP22_R2_RUNTIME_HOLD:',exc,file=sys.stderr);sys.exit(2)
