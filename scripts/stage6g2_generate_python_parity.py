"""Reference only: generate deterministic cases using the unmodified user's Python v1.0."""
from pathlib import Path
import sys,json,random
root=Path(__file__).resolve().parents[1]
src=root/'reference_packages/EN15316_4_10_standard_package_v1.0_final_audit_validated.zip'
import zipfile, tempfile
with tempfile.TemporaryDirectory() as t:
    with zipfile.ZipFile(src) as z:
        z.extractall(t)
    p=Path(t)/'standard_package'
    sys.path.insert(0,str(p))
    from standard_core.monthly import monthly_wps_yield_fallback_kwh,monthly_wps_yield_product_curve_kwh
    from standard_core.product_power_curve import ProductPowerCurve,ProductPowerClass
    from standard_core.power import mean_power_coefficient
    from standard_core.weibull import weibull_frequency_density_per_m_s
    rng=random.Random(15316410)
    rows=[]
    months=[('2024-02',29),('2025-02',28),('2026-04',30),('2026-01',31)]
    for i in range(400):
        ym,days=months[i%4]
        route='fallback' if i%2==0 else 'product'
        wind=rng.uniform(2,15); height=rng.uniform(4,45); h_ref=rng.uniform(5,18)
        alpha=rng.uniform(0.02,0.37); k=rng.uniform(1.1,3.5)
        density=rng.uniform(1.05,1.3); area=rng.uniform(4,70)
        supplied=None if i%3 else rng.uniform(3,17)
        input={'id':i,'route':route,'month':ym,'days':days,'referenceWind':wind,'referenceHeight':h_ref,'hubHeight':height,'alpha':alpha,'shape':k,'density':density,'area':area,'scale':supplied}
        if route=='fallback':
            mean=rng.uniform(.05,.4); input['meanCoefficient']=mean
            out=monthly_wps_yield_fallback_kwh(wind,h_ref,height,alpha,days,area,density,k,mean,4.0,16.0,supplied)
        else:
            lo=rng.choice([2,3,4,5]); hi=rng.choice([14,16,18,20]);
            powers=[]; classes=[]
            for l in range(lo,hi):
                power=min(50000, 1.7*l**3*rng.uniform(.65,1.15))
                powers.append(power);classes.append(ProductPowerClass(float(l),float(l+1),power))
            input['classes']=[{'lower':c.lower_bound_m_s,'upper':c.upper_bound_m_s,'watts':c.capacity_w} for c in classes]
            curve=ProductPowerCurve(tuple(classes),None,'PRODUCT:fixture')
            out=monthly_wps_yield_product_curve_kwh(wind,h_ref,height,alpha,days,k,supplied,curve)
        ref={'hub':out['hub_height_wind_velocity_m_s'],'scale':out['weibull_scale_factor_m_s'], 'scaleSource':out['weibull_scale_factor_source'], 'energy':out['monthly_net_electricity_production_kwh'],
            'classes':[{'lower':v['class_lower_bound_m_s'],'upper':v['class_upper_bound_m_s'],'fraction':v['frequency_fraction'],'hours':v['operating_time_h'],'power':v['wps_capacity_w'],'energy':v['class_energy_kwh']} for v in out['class_results']]}
        rows.append({'input':input,'reference':ref})
    # Published Annex C replay is a DIAGNOSTIC, not a passing original-standard example.
    for mode, filename in [('fallback','minimal_case_example.json'),('product','annex_c_printed_power_curve_replay.json')]:
        example=json.loads((p/'examples'/filename).read_text())
        input={'id':len(rows),'route':mode,'month':'2026-04','days':30,
            'referenceWind':example['reference_wind_velocity_m_s'],'referenceHeight':example['reference_height_m'],
            'hubHeight':example['hub_height_m'],'alpha':example['height_exponent'],
            'shape':example['weibull_form_factor'],'density':example.get('air_density_kg_m3',1.225),
            'area':example.get('rotor_area_m2',38),'scale':example['weibull_scale_factor_m_s']}
        if mode=='fallback':
            input['meanCoefficient']=example['mean_power_coefficient']
            out=monthly_wps_yield_fallback_kwh(input['referenceWind'],input['referenceHeight'],input['hubHeight'],input['alpha'],30,
                input['area'],input['density'],input['shape'],input['meanCoefficient'],4.,16.,None)
        else:
            input['classes']=[{'lower':c['lower_bound_m_s'],'upper':c['upper_bound_m_s'],'watts':c['capacity_w']} for c in example['product_power_classes']]
            curve=ProductPowerCurve(tuple(ProductPowerClass(c['lower'],c['upper'],c['watts']) for c in input['classes']),None,'ANNEX_C_PRINTED_VALIDATION_ONLY')
            out=monthly_wps_yield_product_curve_kwh(input['referenceWind'],input['referenceHeight'],input['hubHeight'],input['alpha'],30,input['shape'],None,curve)
        ref={'hub':out['hub_height_wind_velocity_m_s'],'scale':out['weibull_scale_factor_m_s'],'scaleSource':out['weibull_scale_factor_source'],
            'energy':out['monthly_net_electricity_production_kwh'],
            'classes':[{'lower':v['class_lower_bound_m_s'],'upper':v['class_upper_bound_m_s'],'fraction':v['frequency_fraction'],
            'hours':v['operating_time_h'],'power':v['wps_capacity_w'],'energy':v['class_energy_kwh']} for v in out['class_results']]}
        rows.append({'input':input,'reference':ref})
    (root/'tests/IVANCALC.Epb.EN15316Part410Stage6G2.NumericalParity.Tests/fixtures/python_parity_402.json').write_text(json.dumps(rows,indent=1)+'\n')
    (root/'tests/IVANCALC.Epb.EN15316Part410Stage6G2.NumericalParity.Tests/fixtures/annex_c_diagnostic.json').write_text(json.dumps({'published_kwh':2984.262,'fallback_kwh':rows[-2]['reference']['energy'],
      'printed_class_curve_kwh':rows[-1]['reference']['energy'],'status':'SOURCE_NONCLOSURE_NOT_PATCHED'},indent=2)+'\n')
    (root/'tests/IVANCALC.Epb.EN15316Part410Stage6G2.NumericalParity.Tests/fixtures/reference_provenance.json').write_text(json.dumps({'python_release':'v1.0','seed':15316410,'cases':402,'repository':'EN15316_4_10_standard_package_v1.0_final_audit_validated.zip','status':'Python independent numerical oracle; Annex C full closure remains unresolved'},indent=2)+'\n')
    print(len(rows), 'records, first',rows[0]['reference']['energy'])
