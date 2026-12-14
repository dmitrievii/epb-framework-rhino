using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Exact H5056 -> H5050 generator provenance, explicitly non-additive.
/// This module does not split or synthesize generator energy and never assigns
/// generation-only identity to the H5056 aggregate distribution/plant auxiliaries.</summary>
public static class H5050NativeGenerationLineage
{
    public static void Attach(List<H5050MonthlyEnergyFlow> flows, int firstZoneFlow,
        H5056ZoneHeatingDhwSystemResult zone)
    {
        ArgumentNullException.ThrowIfNull(flows);
        ArgumentNullException.ThrowIfNull(zone);
        if (firstZoneFlow < 0 || firstZoneFlow > flows.Count)
            throw new ArgumentOutOfRangeException(nameof(firstZoneFlow));
        if (zone.NativeGeneratorIdentity is not { } identity) return;
        identity.Validate();
        if (identity.ZoneId != zone.ZoneId ||
            zone.GeneratorClassification is { } classification &&
                (classification.GeneratorKind != identity.Kind || classification.Fuel != identity.Carrier))
            throw new InvalidOperationException("EN4-6A4-101: frozen generator and H5056 source zone/classification differ");
        if(zone.PhysicalSecondaryBoiler is {} secondary)
        {
            secondary.Validate();
            if(secondary.SystemId!=identity.SystemId || secondary.GeneratorId==identity.GeneratorId || identity.Carrier!=H5056EnergyCarrier.Electricity ||
                zone.Readiness.NormativelyClosed || zone.PhysicalHeatingGeneration is not null)
                throw new InvalidOperationException("REF7P: incompatible typed comparative generator lineage.");
            var secondaryCarrier=secondary.Carrier==H5056EnergyCarrier.NaturalGas?H5050EnergyCarrier.GaseousFossil:H5050EnergyCarrier.SolidBiogenic;
            void AttachDeclared(H5050EnergyUse service,H5050EnergyCarrier carrier,string generator,MonthlyValues<EnergyKWh> expected)
            {
                var matches=Enumerable.Range(firstZoneFlow,flows.Count-firstZoneFlow).Where(i=>flows[i].Use==service && flows[i].Carrier==carrier && !flows[i].IsExport).ToArray();
                if(expected.AnnualSum<=1e-12){if(matches.Length!=0) throw new InvalidOperationException("REF7P unexpected zero-energy lineage row.");return;}
                if(matches.Length!=1 || Enumerable.Range(0,12).Any(m=>Math.Abs(flows[matches[0]].EnergyKilowattHours[m]-expected[m])>1e-7*Math.Max(1,Math.Abs(expected[m]))))
                    throw new InvalidOperationException("REF7P declared generator lineage does not match computed carrier ledger.");
                int i=matches[0];var flow=flows[i];
                flows[i]=flow with {NativeGeneratorComponents=new[]{new H5050NativeGeneratorComponent(
                    $"H5056/ZONE:{zone.ZoneId.Value}/SYSTEM:{identity.SystemId}/GENERATOR:{generator}/SERVICE:{service}",identity.SystemId,generator,zone.ZoneId.Value,service,carrier,
                    expected,"REF7P typed comparative physical owner; no normative source closure",false,false)}};
            }
            AttachDeclared(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,identity.GeneratorId,zone.Ledger.GenerationFinalEnergyElectricityHeating);
            AttachDeclared(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,identity.GeneratorId,zone.Ledger.GenerationFinalEnergyElectricityDhw);
            AttachDeclared(H5050EnergyUse.SpaceHeating,secondaryCarrier,secondary.GeneratorId,secondaryCarrier==H5050EnergyCarrier.GaseousFossil?zone.Ledger.GenerationFinalEnergyGaseousHeating:zone.Ledger.GenerationFinalEnergySolidBiogenicHeating);
            return;
        }
        // A single source generator is NOT proof that a total H5056 aggregate can be
        // attributed to this generator if fuel routing/carryover is mixed.
        if (identity.Carrier==H5056EnergyCarrier.DistrictHeat && identity.Kind==H5056GeneratorKind.DistrictHeating &&
            zone.GeneratorClassification is {IndependentProductionGenerator:true, DistrictSupplyClass:H5056DistrictSupplyClass.NonRenewable} &&
            zone.Preset==H5056HeatingDhwPreset.EfhDistrictHeating70_55 && identity.ServesHeating && identity.ServesDhw &&
            !zone.Readiness.NormativelyClosed) return; // District exchanger ownership is retained on H5056; do not attach boiler-specific native components.
        if (identity.Carrier is H5056EnergyCarrier.Mixed or H5056EnergyCarrier.DistrictHeat)
            throw new InvalidOperationException("EN4-6A4-102: mixed/district carrier cannot claim a boiler identity");
        var carrier = H5050EnergyFlowFactory.MapCarrier(identity.Carrier, zone.Preset);
        foreach (var service in new[] { H5050EnergyUse.SpaceHeating, H5050EnergyUse.DomesticHotWater })
        {
            if (service == H5050EnergyUse.SpaceHeating && !identity.ServesHeating ||
                service == H5050EnergyUse.DomesticHotWater && !identity.ServesDhw) continue;
            var matches = Enumerable.Range(firstZoneFlow, flows.Count - firstZoneFlow)
                .Where(i => flows[i].Use == service && !flows[i].IsExport &&
                    flows[i].Carrier == carrier && flows[i].EnergyKilowattHours.AnnualSum > 1e-12).ToArray();
            // More than one component is ambiguous. A wrong-carrier service is also
            // ambiguous; it may indicate bivalent operation, so NO identity is asserted.
            var competing = flows.Skip(firstZoneFlow).Any(x => x.Use == service && !x.IsExport &&
                x.Carrier != carrier && x.EnergyKilowattHours.AnnualSum > 1e-12);
            if (matches.Length != 1 || competing) continue;
            var i = matches[0];
            var flow = flows[i];
            var source = $"H5056/ZONE:{zone.ZoneId.Value}/SYSTEM:{identity.SystemId}/GENERATOR:{identity.GeneratorId}/SERVICE:{service}";
            var native = new H5050NativeGeneratorComponent(source, identity.SystemId,
                identity.GeneratorId, zone.ZoneId.Value, service, carrier,
                flow.EnergyKilowattHours, "ÖNORM H 5056-1:2025 source-separated service generation; " + identity.Source,
                true, zone.Readiness.NormativelyClosed && zone.CompleteHeatingEnergyDemandCalculated);
            flows[i] = flow with { NativeGeneratorComponents = new[] { native } };
        }
    }
}
