using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Non-additive exact physical source ownership for H5056 Stage6B5/6B6
/// after H5056 has been atomically rebased. This does not create any final energy.</summary>
public static class H5050SharedPhysicalGeneratorLineage
{
    public static void Attach(List<H5050MonthlyEnergyFlow> flows,int firstZoneFlow,
        H5056ZoneHeatingDhwSystemResult zone)
    {
        if(zone.PhysicalHeatingGeneration is not { } p)return;
        if(p.ZoneId!=zone.ZoneId.Value)
            throw new InvalidOperationException("EN4-6B6-201: physical H5056 zone ownership mismatch");
        void AttachOne(string generator,H5050EnergyCarrier carrier,MonthlyValues<EnergyKWh> input,string evidence)
        {
            if(input.AnnualSum<=1e-12)return;
            var matches=Enumerable.Range(firstZoneFlow,flows.Count-firstZoneFlow)
                .Where(i=>flows[i].Use==H5050EnergyUse.SpaceHeating && !flows[i].IsExport &&
                    flows[i].Carrier==carrier).ToArray();
            if(matches.Length!=1 || Enumerable.Range(0,12).Any(m=>
                Math.Abs(flows[matches[0]].EnergyKilowattHours[m]-input[m])>
                1e-7*Math.Max(1,Math.Abs(input[m]))))
                throw new InvalidOperationException("EN4-6B6-202: source-exact H5050 physical component mismatch");
            var i=matches[0];
            if(flows[i].NativeGeneratorComponents.Count!=0)
                throw new InvalidOperationException("EN4-6B6-203: duplicate frozen and physical generator ownership");
            flows[i]=flows[i] with { NativeGeneratorComponents=new[]{new H5050NativeGeneratorComponent(
                $"H5056/{p.ZoneId}/HEATING/{p.SystemId}/{generator}",p.SystemId,
                generator,p.ZoneId,H5050EnergyUse.SpaceHeating,carrier,input,evidence,
                false,zone.Readiness.NormativelyClosed && zone.CompleteHeatingEnergyDemandCalculated)} };
        }
        AttachOne(p.HeatPumpGeneratorId,H5050EnergyCarrier.Electricity,p.CompressorElectricity,p.Evidence);
        if(p.BackupGeneratorId is not null && p.BackupFuel.AnnualSum>1e-12)
        {
            if(!Enum.TryParse<H5050EnergyCarrier>(p.BackupFuelCarrier,out var carrier) ||
                carrier is not (H5050EnergyCarrier.GaseousFossil or H5050EnergyCarrier.LiquidFossil or H5050EnergyCarrier.SolidBiogenic))
                throw new InvalidOperationException("EN4-6B6-204: incompatible backup source carrier");
            AttachOne(p.BackupGeneratorId,carrier,p.BackupFuel,p.Evidence);
        }
    }
}
