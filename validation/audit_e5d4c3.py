"""Independent Python reconstruction of E5D4C3 C# receipt equations; no production imports."""
import sys,json,math,calendar,collections
j=json.load(open(sys.argv[1])); counts=collections.Counter(); outcomes=collections.Counter()
def eq(a,b,k):
    assert math.isclose(a,b,rel_tol=1e-10,abs_tol=1e-8),(k,a,b)
    counts[k]+=1
def check(ok,k):
    assert ok,k
    counts[k]+=1
coef={'Otto':((78,3,None,None,3.6,.5,27.8),(79,3,72,3,3.6,.5,27.3)), 'Diesel':((78,2.5,None,None,3.6,.5,26.5),(79,2.5,72,2.5,3.6,.5,25.5)), 'FuelCell':((80,1.5,None,None,6.4,1,36.4),)*2, 'Stirling':((79,2.5,None,None,3.6,.5,20.5),)*2}
for row in j['receipts']:
    r=row['Input']; p=row['Equipment']; kind=r['GeneratorId'].split('-')[0]; a,b,c,d,e,f,g=coef[kind][int(p['Modulating'])]; P=p['NominalKW'];
    full=(a+b*math.log10(P))/100; ef=full*g/100; tf=full-ef
    eq(p['Full']['OverallEfficiency'],full,'rating');eq(p['Full']['ElectricalEfficiency'],ef,'rating');eq(p['Full']['ThermalEfficiency'],tf,'rating');eq(p['TestStandbyFactor'],(e-f*math.log10(P/tf))/100,'standby rating')
    half=None if c is None else (c+d*math.log10(P))/100
    check((p['Half'] is None)==(half is None),'missing half point')
    if half is not None:
        eh=half*g/100;th=half-eh
        eq(p['Half']['OverallEfficiency'],half,'rating');eq(p['Half']['ElectricalEfficiency'],eh,'rating');eq(p['Half']['ThermalEfficiency'],th,'rating')
    q=r['HeatingKWh']+r['DhwKWh'];h=24*max(r['UsageDays'],r['HeatingDays']);potential=P*h;load=q/potential;ratio=r['HigherToLowerRatio'];
    eq(row['AvailableHours'],h,'calendar');eq(row['RequestedKWh'],q,'demand');eq(row['LoadFactor'],load,'load');check(not row['StatutoryAdmitted'],'no admission')
    if q>potential:
        check(not row['CapacityAdequate'] and row['PhysicalFuelHhvKWh'] is None,'capacity HOLD');outcomes['capacity_hold']+=1;continue
    if P*ef/tf>50+1e-10:
        check(row['CapacityAdequate'] and row['PhysicalFuelHhvKWh'] is None and row['Finding'].startswith('SCOPE'),'scope HOLD');outcomes['scope_hold']+=1;continue
    if p['Modulating'] and half is None and q>0:
        check(row['CapacityAdequate'] and row['PhysicalFuelHhvKWh'] is None,'missing-rating HOLD');outcomes['missing_rating_hold']+=1;continue
    outcomes['calculated']+=1
    mean=max(40,(r['HeatingKWh']*r['HeatingMeanC']+r['DhwKWh']*r['DhwStoreC'])/q if q else r['HeatingMeanC']);sb=(e-f*math.log10(P/tf))/100*(mean-r['AmbientC'])/50 if r['StandbyEnabled'] else 0
    if q==0: rt=0;active=[(0,tf,ef)];raw_e=0;raw_loss=potential*sb
    elif not p['Modulating']: rt=q/P;active=[(q,tf,ef)];raw_e=q*ef/tf;raw_loss=q*(ratio/full-1)+P*(h-rt)*sb
    elif load<.5: rt=q/(P*.5);active=[(q,th,eh)];raw_e=q*eh/th;raw_loss=q*(ratio/half-1)+P*(h-rt)*sb
    else:
        rt=h; w=(load-.5)/.5; active=[(P*h*w,tf,ef),(P*h*(1-w)*.5,th,eh)];raw_e=active[0][0]*ef/tf-active[1][0]*eh/th;raw_loss=sum((energy*(ratio/eta-1) for (energy,eta) in [(active[0][0],full),(active[1][0],half)]))
    idle=P*(h-rt)*sb;fuel=sum(energy/thermal*ratio for energy,thermal,elec in active)+idle;electric=sum(energy*elec/thermal for energy,thermal,elec in active);loss=fuel-q-electric;aux=r['ExternalAuxiliaryKW']*rt
    for k,v in [('RuntimeHours',rt),('StandbyFactor',sb),('LiteralLossKWh',raw_loss),('LiteralElectricRawKWh',raw_e),('LiteralElectricNonnegativeKWh',max(0,raw_e)),('LiteralDerivedFuelKWh',q+max(0,raw_loss)+max(0,raw_e)),('PhysicalFuelHhvKWh',fuel),('PhysicalElectricityKWh',electric),('PhysicalLossHhvKWh',loss),('StandbyFuelHhvKWh',idle),('ExternalAuxiliaryKWh',aux)]:eq(row[k],v,k)
    al=row['ServiceAllocation'];s=r['HeatingKWh']/q if q else 0
    for k,v in [('HeatingFuelKWh',fuel*s),('DhwFuelKWh',fuel*(1-s) if q else 0),('UnallocatedFuelKWh',0 if q else fuel),('HeatingElectricityKWh',electric*s),('DhwElectricityKWh',electric*(1-s)),('HeatingAuxKWh',aux*s),('DhwAuxKWh',aux*(1-s) if q else 0),('UnallocatedAuxKWh',0 if q else aux)]:eq(al[k],v,'allocation')
    eq(sum(x[0] for x in active),q,'heat balance');eq(fuel,q+electric+loss,'carrier closure')
    if raw_e<0: outcomes['negative_literal_electricity']+=1
result={'checks':sum(counts.values()),'passed':sum(counts.values()),'categories':dict(counts),'outcomes':dict(outcomes),'rows':len(j['receipts'])}
print(json.dumps(result,indent=2))
