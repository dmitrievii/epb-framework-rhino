#!/usr/bin/env python3
"""Independent audit of gross physical-carrier reporting; not an Austrian EPC calculator.
Historical physical.v1 archives can be reconciled without running the solver again.
If an E3 projection exists, compare its monthly transfers and reference factors too.
"""
import argparse, collections, csv, io, json, math, pathlib, zipfile

def audit(path):
    def eq(a,b,label):
        if not math.isfinite(a) or not math.isfinite(b) or abs(a-b)>1e-7+1e-9*max(abs(a),abs(b)):
            raise ValueError(f'{path.name}: {label}: {a} != {b}')
    def maps(a,b,label):
        for k in a.keys()|b.keys():eq(a.get(k,0),b.get(k,0),f'{label} {k}')
    def truth(s):
        if s.lower() not in ('true','false'):raise ValueError('invalid flag')
        return s.lower()=='true'
    with zipfile.ZipFile(path) as z:
        def read(n):return json.loads(z.read(n))
        def rows(n):
            with z.open(n) as f:yield from csv.DictReader(io.TextIOWrapper(f,encoding='utf-8',newline=''))
        m=read('manifest.json');s=read('summary.json')
        if m['schema']!='ivancalc.r7h6.physical.v1' or m['nationalCompliance']!='Not evaluated':raise ValueError('wrong physical schema')
        cal={};hours=collections.Counter();init=0
        for row in rows('hourly/calendar.csv'):
            h=int(row['hour']); flag=truth(row['initialization']);period=row['interval_start'][:7]
            if h!=len(cal):raise ValueError('invalid calendar sequence')
            cal[h]=(period,flag);init+=flag
            if not flag:hours[period]+=1
        if len(cal)!=s['acceptedHours'] or init!=s['initializationHours'] or sum(hours.values())!=s['reportingHours']:raise ValueError('calendar coverage')
        carrier=collections.defaultdict(float);device=collections.defaultdict(float);monthly=collections.defaultdict(float);device_month=collections.defaultdict(float);initial=collections.defaultdict(float);transfers=collections.defaultdict(lambda:[0.,0.]);use=collections.defaultdict(lambda:collections.defaultdict(float))
        for p in rows('hourly/postings.csv'):
            h=int(p['hour']);period,flag=cal[h];q=float(p['signed_kwh']);kind=p['type'];src=p['from'];dst=p['to']
            if flag!=truth(p['initialization']) or not math.isfinite(q):raise ValueError('posting identity or value')
            if kind=='Carrier':
                if not src.startswith('carrier/') or q<0:raise ValueError('invalid carrier posting')
                c=src[8:]
                if flag:initial[c]+=q
                else:
                    carrier[c]+=q;device[dst,c]+=q;monthly[period,c]+=q;device_month[period,dst,c]+=q;use[period]['purchasedKwh']+=q
                    for prefix,name in [('lighting/','lightingElectricityKwh'),('fan/','fanElectricityKwh'),('pump/','pumpElectricityKwh'),('steam/','humidificationElectricityKwh'),('ahu-aux/','ahuAuxiliaryElectricityKwh')]:
                        if dst.startswith(prefix):use[period][name]+=q
            if flag:continue
            t=transfers[period,kind,src,dst];t[0]+=max(q,0);t[1]+=max(-q,0)
            if kind=='TerminalDelivery':use[period]['roomHeatingKwh']+=max(q,0);use[period]['roomCoolingKwh']+=max(-q,0)
            if kind=='CoilAirTransfer':use[period]['ahHeatingKwh']+=max(q,0);use[period]['ahCoolingKwh']+=max(-q,0)
            if kind=='DhwDelivery':use[period]['dhwDeliveredKwh']+=max(q,0)
        maps(carrier,{r['carrier']:r['kwh'] for r in s['reporting']},'reporting carrier');maps(initial,{r['carrier']:r['kwh'] for r in s['initialization']},'initialization')
        maps(monthly,{(r['period'],r['carrier']):r['kwh'] for r in s['monthly']},'month carrier');maps(device,{(r['device'],r['carrier']):r['kwh'] for r in s['devices']},'device carrier')
        maps({c:carrier.get(c,0)+initial.get(c,0) for c in carrier.keys()|initial.keys()},{r['carrier']:r['kwh'] for r in s['all']},'all carrier')
        total=sum(carrier.values());unconverted=sum(q for c,q in carrier.items() if c!='Electricity');primary=None if unconverted else total*1.43;co2=None if unconverted else total*.074
        checked=False
        if 'reporting/at_reference_projection.json' in z.namelist():
            r=read('reporting/at_reference_projection.json')
            if r['schema']!='ivancalc.r7h6.at-reporting.v1' or r['acceptedEvidenceFingerprint']!=m['acceptedEvidenceFingerprint'] or r['nationalCompliance']!='Not evaluated' or r['basis']!='Oib2025AnnualReference':raise ValueError('projection identity or unsupported audit basis')
            if set(hours)!={a['period'] for a in r['physicalMonths']}:raise ValueError('month coverage')
            for a in r['physicalMonths']:
                period=a['period'];eq(a['reportingHours'],hours[period],'reporting hours')
                for k in ('purchasedKwh','roomHeatingKwh','roomCoolingKwh','ahHeatingKwh','ahCoolingKwh','dhwDeliveredKwh','lightingElectricityKwh','fanElectricityKwh','pumpElectricityKwh','humidificationElectricityKwh','ahuAuxiliaryElectricityKwh'):eq(a[k],use[period].get(k,0),k)
            rt={(a['period'],a['kind'],a['from'],a['to']):(a['positiveKwh'],a['negativeMagnitudeKwh']) for a in r['monthlyTransfers']}
            if rt.keys()!=transfers.keys():raise ValueError('transfer identity')
            for k,v in transfers.items():eq(v[0],rt[k][0],'positive transfer');eq(v[1],rt[k][1],'negative transfer')
            rr=r['conversionRows'];maps(device_month,{(a['period'],a['device'],a['physicalCarrier']):a['purchasedKwh'] for a in rr},'conversion energy')
            if unconverted:raise ValueError('audit only qualifies automatic electricity mapping; other carriers require separate audit')
            for a in rr:
                q=a['purchasedKwh'];eq(a['primaryKwh'],q*1.43,'row PE');eq(a['nonRenewablePrimaryKwh'],q*.43,'row PE nonrenewable');eq(a['renewablePrimaryKwh'],q,'row PE renewable');eq(a['co2EquivalentKg'],q*.074,'row CO2')
            for a in r['monthlyProjection']:
                q=sum(v for (period,c),v in monthly.items() if period==a['period']);b=a['totals'];eq(b['purchasedKwh'],q,'monthly PE input');eq(b['primaryKwh'],q*1.43,'monthly PE');eq(b['co2EquivalentKg'],q*.074,'monthly CO2')
            b=r['reportingProjection'];eq(b['purchasedKwh'],total,'projection total');eq(b['primaryKwh'],primary,'annual PE');eq(b['co2EquivalentKg'],co2,'annual CO2');checked=True
        return {'file':path.name,'status':'PASS','native_e3_projection_checked':checked,'reporting_hours':sum(hours.values()),'initialization_hours':init,'months':len(hours),'physical_purchased_kwh':total,'unconverted_kwh':unconverted,'annual_reference_primary_kwh':primary,'annual_reference_co2_kg':co2,'monthly_physical':[{**dict(use[p]),'period':p,'hours':hours[p]} for p in sorted(hours)],'accepted_evidence_fingerprint':m['acceptedEvidenceFingerprint']}

if __name__=='__main__':
    ap=argparse.ArgumentParser();ap.add_argument('archives',nargs='+',type=pathlib.Path);args=ap.parse_args()
    for path in args.archives:print(json.dumps(audit(path),allow_nan=False),flush=True)
