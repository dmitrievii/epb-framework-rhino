using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Non-posting Eq.86/87 reporting projection for the isolated residential district-heating
/// ledger. No energy is added to the parent ledger. Reject ambiguous owners, mixed generation,
/// cooling-period fan transfers and other loads rather than manufacturing a service split.</summary>
public static class H5050DistrictHeatingServiceReport
{
    public sealed record Row(string Name, H5050EnergyCarrier Carrier, MonthlyValues<EnergyKWh> Energy,
        H5050ConvertedMonthly Converted);
    public static IReadOnlyList<Row> Build(H5050EnergyCarrierLedger ledger) => BuildSingleCarrier(ledger, H5050EnergyCarrier.DistrictHeatNonRenewable);

    /// <summary>Isolated gas-only service projection; no posting or mixed-generator allocation.</summary>
    public static IReadOnlyList<Row> BuildGas(H5050EnergyCarrierLedger ledger) => BuildSingleCarrier(ledger, H5050EnergyCarrier.GaseousFossil);

    /// <summary>Non-additive service projection from the existing coupled NWG carrier ledger.
    /// Heating/DHW split reuses B12Z; cooling retains its own carriers. No new energy posting.</summary>
    public static IReadOnlyList<Row> BuildNwgComparison(H5050EnergyCarrierLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        var flows=ledger.Flows;
        if(flows.Any(f=>f.IsExport || f.ResidentialCoolingFanOutsideNormativeScope || f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0)))
            throw new InvalidOperationException("Unsupported NWG service projection flow.");
        var thermal=flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater).Select(f=>f.Carrier).Distinct().ToArray();
        if(thermal.Length!=1 || thermal[0] is not (H5050EnergyCarrier.DistrictHeatRenewable or H5050EnergyCarrier.DistrictHeatNonRenewable or H5050EnergyCarrier.DistrictHeatChp or H5050EnergyCarrier.WasteHeat))
            throw new InvalidOperationException("NWG service projection requires one district heat owner.");
        bool IsFan(H5050MonthlyEnergyFlow f,string path)=>f.Use==H5050EnergyUse.Ventilation && f.NativeAuxiliaryComponents.Count==1 && f.NativeAuxiliaryComponents[0].SourceComponentPath.EndsWith(path,StringComparison.Ordinal);
        var heating=flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary || IsFan(f,"/HEATING_PERIOD_AIR_TRANSPORT")).ToArray();
        var result=BuildSingleCarrier(new H5050EnergyCarrierLedger(heating),thermal[0]).ToList();
        string Service(H5050MonthlyEnergyFlow f) => f.Use switch {
            H5050EnergyUse.Cooling=>"cooling",
            H5050EnergyUse.Ventilation when f.UncooledNwgFanOutsideCertificateScope=>"technical_only_cooling_period_fan",
            H5050EnergyUse.Ventilation when IsFan(f,"/COOLING_AIR_TRANSPORT")=>"cooling",
            H5050EnergyUse.Lighting=>"lighting",H5050EnergyUse.Humidification=>"humidification",
            H5050EnergyUse.OperationalElectricity=>"operational_electricity",
            _=>throw new InvalidOperationException("Unresolved NWG service owner: "+f.Use)
        };
        foreach(var group in flows.Where(f=>!heating.Contains(f)).GroupBy(f=>(Name:Service(f),f.Carrier)))
        {
            var e=H5050EquationKernel.Sum(group.Select(f=>f.EnergyKilowattHours).ToArray());
            result.Add(new(group.Key.Name,group.Key.Carrier,e,H5050EquationKernel.Convert(e,H5050ConversionFactorCatalog.Resolve(group.Key.Carrier))));
        }
        for(int m=0;m<12;m++) if(Math.Abs(result.Sum(x=>x.Energy[m])-flows.Sum(x=>x.EnergyKilowattHours[m]))>1e-7*Math.Max(1,flows.Sum(x=>x.EnergyKilowattHours[m])))
            throw new InvalidOperationException("NWG service projection does not conserve technical imports.");
        return result.AsReadOnly();
    }

    private static IReadOnlyList<Row> BuildSingleCarrier(H5050EnergyCarrierLedger ledger, H5050EnergyCarrier thermalCarrier)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        var rh = new List<MonthlyValues<EnergyKWh>>(); var tw = new List<MonthlyValues<EnergyKWh>>();
        var rhAux = new List<MonthlyValues<EnergyKWh>>(); var twAux = new List<MonthlyValues<EnergyKWh>>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var flow in ledger.Flows)
        {
            if (flow.IsExport || flow.ResidentialCoolingFanOutsideNormativeScope || flow.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0))
                throw new InvalidOperationException("B12Z unsupported district service report flow");
            switch (flow.Use)
            {
                case H5050EnergyUse.SpaceHeating when flow.Carrier==thermalCarrier: rh.Add(flow.EnergyKilowattHours); break;
                case H5050EnergyUse.DomesticHotWater when flow.Carrier==thermalCarrier: tw.Add(flow.EnergyKilowattHours); break;
                case H5050EnergyUse.Ventilation when flow.Carrier==H5050EnergyCarrier.Electricity:
                    H5050NativeAuxiliaryProvenance.Validate(flow.EnergyKilowattHours,flow.NativeAuxiliaryComponents);
                    foreach(var c in flow.NativeAuxiliaryComponents)
                        if(!keys.Add(c.SourceComponentPath)||c.Owner!="VENTILATION") throw new InvalidOperationException("B12Z ambiguous ventilation owner");
                    rhAux.Add(flow.EnergyKilowattHours); break;
                case H5050EnergyUse.HeatingAuxiliary when flow.Carrier==H5050EnergyCarrier.Electricity:
                    H5050NativeAuxiliaryProvenance.Validate(flow.EnergyKilowattHours,flow.NativeAuxiliaryComponents);
                    foreach(var c in flow.NativeAuxiliaryComponents)
                    {
                        if(!keys.Add(c.SourceComponentPath)||!c.SourceComponentPath.StartsWith("H5056/",StringComparison.Ordinal)) throw new InvalidOperationException("B12Z duplicate or foreign component");
                        switch(c.SourceComponentPath.Split('/').Last())
                        {
                            case "DHW_DISTRIBUTION": case "DHW_STORAGE": case "DHW_HEAT_EXCHANGER": case "DHW_GENERATION": twAux.Add(c.MonthlyKilowattHours); break;
                            case "HEATING_EMISSION": case "HEATING_HYDRONIC_DISTRIBUTION": case "HEATING_STORAGE": case "HEATING_GENERATION": rhAux.Add(c.MonthlyKilowattHours); break;
                            default: throw new InvalidOperationException("B12Z unresolved auxiliary service owner: "+c.SourceComponentPath);
                        }
                    }
                    break;
                default: throw new InvalidOperationException("B12Z unsupported use/carrier: "+flow.Use+"/"+flow.Carrier);
            }
        }
        Row Make(string name,H5050EnergyCarrier carrier,List<MonthlyValues<EnergyKWh>> values)
        {
            var energy=H5050EquationKernel.Sum(values.ToArray());
            return new(name,carrier,energy,H5050EquationKernel.Convert(energy,H5050ConversionFactorCatalog.Resolve(carrier)));
        }
        var rows=new[]{Make("dhw_heat",thermalCarrier,tw),Make("dhw_aux",H5050EnergyCarrier.Electricity,twAux),Make("rh_heat",thermalCarrier,rh),Make("rh_aux_including_fan",H5050EnergyCarrier.Electricity,rhAux)};
        for(int m=0;m<12;m++) if(Math.Abs(rows.Sum(x=>x.Energy[m])-ledger.Flows.Sum(x=>x.EnergyKilowattHours[m]))>1e-7*Math.Max(1,ledger.Flows.Sum(x=>x.EnergyKilowattHours[m]))) throw new InvalidOperationException("B12Z service conservation failure");
        return Array.AsReadOnly(rows);
    }
}
