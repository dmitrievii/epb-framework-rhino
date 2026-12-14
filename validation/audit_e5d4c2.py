"""Independent arithmetic audit of E5D4C2 synthetic receipts; no production imports."""
import sys,json,math,collections
from pathlib import Path
r=json.loads(Path(sys.argv[1]).read_text()); counts=collections.Counter(); failures=[]
def check(k, ok):
    counts[k]+=1
    if not ok: failures.append(k)
def near(k,a,b): check(k, a is not None and math.isclose(a,b,rel_tol=1e-10,abs_tol=1e-8))
def bin1(x): return math.floor(x+0.5) if x>=0 else math.ceil(x-0.5)
annual=collections.defaultdict(lambda:collections.Counter())
for x in r['receipts']:
    e=x['equipment']; c=x['classes']; y=x['result']; t=e['IndoorCelsius']; bp=e['BivalenceCelsius']; m=x['mode']; d=collections.Counter(bin1(sum(h)/24) for h,b in zip(x['day'],x['membership']) if b); h=collections.Counter(bin1(v) for day in x['day'] for v in day); g=sum((t-k)*v for k,v in d.items())
    check('calendar',c['CalendarDays']==len(x['day'])); check('calendar',c['HeatingDays']==sum(d.values()));check('calendar',c['MonthHours']==sum(h.values()));near('HGT',c['ClassDegreeDays'],g);near('HGT',c['ActualDegreeDays'],sum(t-sum(day)/24 for day,b in zip(x['day'],x['membership']) if b))
    check('class_keys',{z['Celsius'] for z in c['Classes']}==set(d)|set(h))
    for z in c['Classes']:
        k=z['Celsius'];check('class_count',z['HeatingDays']==d[k]);check('class_count',z['MonthHours']==h[k]);near('HGT',z['ClassDegreeDays'],(t-k)*d[k])
    sums=collections.Counter(); expected_keys=set()
    for k in sorted(set(d)|set(h)):
        q=x['heat']*(t-k)*d[k]/g if g else 0; w=x['dhw']*h[k]/sum(h.values()); hp=q
        if bp is not None and k<bp:
            hp=0 if m=='Alternative' else q*(t-bp)/(t-k)
        b=q-hp
        if q==0 and w==0: continue
        expected_keys.add(k); z=next(z for z in y['Intervals'] if z['Celsius']==k)
        flow=t+(max(0,(e['HeatingLimitCelsius']-k)/(e['HeatingLimitCelsius']-e['DesignOutdoorCelsius'])))**(1/e['Exponent'])*(e['DesignSupplyCelsius']-t)
        near('flow',z['HeatingSinkCelsius'],flow);near('allocation',z['HpHeatingKWh'],hp);near('allocation',z['BackupHeatingKWh'],b);near('allocation',z['DhwKWh'],w)
        capacity=lambda sink: e['NominalKilowatts']*(1-.00318*(sink-35)+.0233*(k-7))
        ch=capacity(flow) if hp else 0; cw=capacity(55) if w else 0; rh=hp/ch if hp else 0; rw=w/cw if w else 0; available=d[k]*20
        near('capacity',z['HpHeatingCapacityKW'],ch);near('capacity',z['HpDhwCapacityKW'],cw);near('runtime',z['HeatingFullPowerHours'],rh);near('runtime',z['DhwFullPowerHours'],rw);near('backup_power',z['BackupRequiredKW'],b/available if b else 0)
        def cop(sink,fc):
            pl=.974+.05*max(0,fc-.5) if x['large'] else .588+.822*max(0,fc-.5)
            return .42*(273.15+sink)/(sink-k)*pl
        fc=(rh+rw)/h[k] if x['shared'] else rh/available if hp else 0
        el=0
        if hp: v=cop(flow,fc);near('COP',z['HeatingCop'],v);el+=hp/v
        if w: v=cop(55,fc);near('COP',z['DhwCop'],v);el+=w/v
        near('energy',z['DriveKWh'],el);near('energy',z['EnvironmentalKWh'],hp+w-el);check('adequacy',z['Adequate']);sums.update(hp=hp,backup=b,dhw=w,drive=el,environment=hp+w-el)
    check('active_class_keys',{z['Celsius'] for z in y['Intervals']}==expected_keys)
    for key,field in [('hp','HpHeatingKWh'),('backup','BackupHeatingKWh'),('drive','DriveKWh'),('environment','EnvironmentalKWh')]:near('monthly',y[field],sums[key])
    check('admission',y['StatutoryAdmitted'] is False); annual[f"{m}|{'surface' if x['large'] else 'radiator'}|{'shared' if x['shared'] else 'heating'}"].update(sums)
for k in ['overload','backupFail','wFail','jointOnlyFail','disjointFail']:
    z=r[k];check('failure_gate',not z['EquipmentAdequate'] and z['DriveKWh'] is None and z['EnvironmentalKWh'] is None);near('failure_conservation',z['HpHeatingKWh']+z['BackupHeatingKWh'],z['RequestedHeatingKWh'])
check('sensitivity',r['b1']['DriveKWh']<r['b0']['DriveKWh']);check('sensitivity',r['highR']['DriveKWh']>r['lowR']['DriveKWh'])
summary={'checks':sum(counts.values()),'failed':len(failures),'counts':dict(counts),'failures':failures,'annual':{k:dict(v) for k,v in annual.items()},'sensitivities':{k:r[k]['DriveKWh'] for k in ['b0','b1','highR','lowR']}}
print(json.dumps(summary,indent=2));sys.exit(bool(failures))
