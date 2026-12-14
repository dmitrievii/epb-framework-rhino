using IVANCALC.Eaw.Normative.At2025.H5056_1;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Independent source-exact audit: full ISO prepared axis, unique
/// physical generator/pump ownership and the same per-hour water/room/carrier
/// first law. These receipts are read-only, NOT H5056/H5050 postings.</summary>
public static class HydronicAcceptedHourAudit
{
    public sealed record Proof(int PreparedHours,int AnnualHours,int Circuits,int Receipts,
        double AnnualRoomHeatKwh,double AnnualGeneratorHeatKwh,double AnnualPumpElectricityKwh,
        double AnnualGeneratorCarrierKwh,double MaxAbsolutePhysicalResidualKwh,
        string PhysicalReceiptSha256,bool FullAcCertified,string Status)
    {
        public double AnnualGeneratorElectricityKwh {get;init;}
        public double AnnualOtherGeneratorCarrierKwh {get;init;}
    }
    private static InvalidOperationException Hold(string cause)=>new("WP21-R2C-AUDIT-HOLD:"+cause);
    private static bool Near(double a,double b,double tol=1e-6)=>double.IsFinite(a)&&
        double.IsFinite(b)&&Math.Abs(a-b)<=tol*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    public static Proof Verify(IReadOnlyList<FixedSpeedSingleBranchHydronicHourSource.HourReceipt> receipts,
        EpbThermalBalanceResult thermal,EawIso52016HourlyMaterialization materialization,
        EawBuildingSystems systems,string modelFingerprint)
    {
        ArgumentNullException.ThrowIfNull(receipts);
        ArgumentNullException.ThrowIfNull(thermal);
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(systems);
        if(string.IsNullOrWhiteSpace(modelFingerprint))throw Hold("FINGERPRINT_MISSING");
        var mat=materialization.InputsByZoneId;
        var first=mat.Values.First();
        int n=first.Boundary.Count,start=first.InitializationHours,annual=first.AnnualHours;
        if(annual is not (8760 or 8784)||start+annual!=n||
           mat.Values.Any(z=>z.Boundary.Count!=n)||mat.Count!=systems.HourlySourceCouplingLinks.Count)
            throw Hold("FROZEN_CALENDAR_OR_OWNER_INCOMPLETE");
        var zoneHours=thermal.Zones.ToDictionary(z=>z.ZoneId,z=>z.Hourly?.SignedLoadWatts,
            StringComparer.Ordinal);
        if(!zoneHours.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(mat.Keys)||
           zoneHours.Values.Any(v=>v is null||v.Count!=n))throw Hold("MISSING_ACCEPTED_ROOM_HOURS");
        var owners=new Dictionary<string,(string Plant,string Generator,string Pump,
            EawUniversalGenerationPlant Generation,EawResolvedHourlyHeatingCircuit Curve,
            EawHydraulicNetwork Network)>(StringComparer.Ordinal);
        foreach(var link in systems.HourlySourceCouplingLinks)
        {
            if(link.AllocationWeights.Count!=1)throw Hold("UNKNOWN_ZONE_SPLIT");
            var zone=link.AllocationWeights.Keys.Single();
            var plant=systems.Heating[link.HeatingSystemIndex].Data;
            var sys=plant?.ResolvedGenerationPlant;
            var net=link.SharedHydraulicNetwork;
            if(sys?.Generators.Count!=1||net is null||plant?.ResolvedHourlyHeatingCircuit is null||
               !owners.TryAdd(zone,
                ("HeatingSystem-"+(link.HeatingSystemIndex+1),sys.Generators[0].Id,net.PumpDeviceId,
                 sys,plant.ResolvedHourlyHeatingCircuit,net)))
                throw Hold("PHYSICAL_EQUIPMENT_IDENTITY_MISSING");
        }
        if(!owners.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(mat.Keys)||
           owners.Values.Select(x=>x.Pump).Distinct(StringComparer.Ordinal).Count()!=owners.Count||
           owners.Values.Select(x=>x.Generator).Distinct(StringComparer.Ordinal).Count()!=owners.Count||
           receipts.Count!=n*owners.Count)throw Hold("MISSING_OR_DUPLICATE_PHYSICAL_HOURS");
        var emitters=systems.HourlyC4HydronicBoundaries.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);
        double roomAnnual=0,genAnnual=0,pumpAnnual=0,carrierAnnual=0,maxResidual=0,genElectricAnnual=0,otherAnnual=0;
        var b=new StringBuilder("WP21-R2C-V1\n").Append(modelFingerprint).Append('\n');
        var grouped=receipts.GroupBy(x=>x.PreparedHour).ToDictionary(g=>g.Key,g=>g.ToArray());
        if(grouped.Count!=n)throw Hold("HOUR_SKIPPED_OR_DUPLICATED");
        for(int hour=0;hour<n;hour++)
        {
            if(!grouped.TryGetValue(hour,out var rows)||rows.Length!=owners.Count||
               rows.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).Count()!=rows.Length)
                throw Hold("MISSING_DUPLICATE_OR_SHIFTED_HOUR");
            foreach(var r in rows.OrderBy(x=>x.ZoneId,StringComparer.Ordinal))
            {
                if(!owners.TryGetValue(r.ZoneId,out var owner)||
                   r.SystemId!=owner.Plant||r.GeneratorId!=owner.Generator||r.PumpId!=owner.Pump||
                   r.Source!="MODEL:WP21-R2C:ACCEPTED_HOUR"||
                   r.Carrier!=owner.Generation.Generators[0].Carrier)
                    throw Hold("DEVICE_ID_OR_ZONE_OWNER_CHANGED");
                var values=new[]{r.RoomHeatKwh,r.GeneratedHeatKwh,r.GeneratorCarrierKwh,
                    r.PumpElectricityKwh,r.PumpHeatToWaterKwh,r.FlowM3h,r.SupplyC,r.ReturnC,
                    r.PumpHeadKpa,r.HourlyFirstLawResidualKwh,r.EmitterOnHours,r.EmitterOnPowerKw,
                    r.WaterExtractedKwh};
                if(values.Any(x=>!double.IsFinite(x))||r.RoomHeatKwh<0||r.GeneratedHeatKwh<0||
                   r.GeneratorCarrierKwh<0||r.PumpElectricityKwh<0||r.FlowM3h<0||
                   r.EmitterOnHours<0||r.EmitterOnHours>1+1e-6||r.PumpHeadKpa<0)
                    throw Hold("NONFINITE_OR_NEGATIVE_PHYSICAL_QUANTITY hour="+hour+" zone="+r.ZoneId+" values="+string.Join(",",values.Select(x=>x.ToString("R",CultureInfo.InvariantCulture))));
                var accepted=Math.Max(0,zoneHours[r.ZoneId]![hour])*mat[r.ZoneId].Boundary.DurationSeconds[hour]/3_600_000d;
                if(!Near(accepted,r.RoomHeatKwh,1e-7)||
                   !Near(r.RoomHeatKwh,r.WaterExtractedKwh,1e-6)||
                   !Near(r.RoomHeatKwh,r.EmitterOnPowerKw*r.EmitterOnHours,4e-6)||
                   !Near(r.GeneratedHeatKwh+r.PumpHeatToWaterKwh,r.RoomHeatKwh,1e-6)||
                   !Near(r.PumpHeatToWaterKwh,r.PumpElectricityKwh,1e-7)||
                   !Near(r.HourlyFirstLawResidualKwh,0,1e-7))
                    throw Hold("ACCEPTED_ROOM_WATER_PUMP_GENERATOR_FIRST_LAW");
                var boundary=emitters[r.ZoneId];
                var e=boundary.Equipment;
                if(r.RoomHeatKwh>1e-8)
                {
                    // Independent replay from the original frozen hydraulic network,
                    // *not* from the recorded pump flow/electricity.
                    var point=global::IVANCALC.Eaw.Grasshopper.Runtime.Hydronics.FixedSpeedParallelHydronicNetworkSolver.Solve(owner.Network,
                        new Dictionary<string,double>(StringComparer.Ordinal){{r.ZoneId,1}},
                        new Dictionary<string,EawHourlyC4HydronicBoundary>(StringComparer.Ordinal)
                        {{r.ZoneId,boundary}},hour,n);
                    if(!Near(r.FlowM3h,point.TotalFlowM3h,1e-8)||
                       !Near(r.PumpHeadKpa,point.PumpHeadKpa,1e-8)||
                       !Near(r.PumpElectricityKwh,point.ElectricalPowerW*r.EmitterOnHours/1000d,1e-7)||
                       !Near(r.SupplyC,boundary.SourceInletTemperatureC[hour],1e-8))
                        throw Hold("INDEPENDENT_PUMP_FLOW_PRESSURE_ELECTRICITY_SOURCE_MISMATCH");
                    var nominal=e.NominalEmitterPowerKw/
                        (e.WaterVolumetricHeatCapacityKwhPerM3K*e.NominalWaterDeltaK);
                    var zoneTemp=thermal.Zones.Single(z=>z.ZoneId==r.ZoneId).Hourly!
                        .AirTemperatureCelsius[hour];
                    var on=global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.EvaluateOnCapacity(
                        zoneTemp,r.SupplyC,e.NominalEmitterPowerKw,
                        e.NominalMeanWaterToAirDeltaK,e.NominalWaterDeltaK,e.EmitterExponent,
                        e.WaterVolumetricHeatCapacityKwhPerM3K,e.MaximumEmitterFlowTemperatureC,
                        false,point.TotalFlowM3h/nominal);
                    if(!Near(r.ReturnC,on.ReturnTemperatureC,1e-7)||
                       !Near(r.EmitterOnPowerKw,on.HeatPowerKw,1e-6))
                        throw Hold("INDEPENDENT_C4_EMITTER_RETURN_MISMATCH");
                }
                else if(r.PumpElectricityKwh>1e-9 || r.PumpHeatToWaterKwh>1e-9 ||
                        r.FlowM3h>1e-9 ||r.PumpHeadKpa>1e-9 ||r.EmitterOnHours>1e-9)
                    throw Hold("PUMP_BOOKED_WHILE_OFF");
                // Independently replay native physical generator from its
                // frozen Single-controller plant; no invented H5056 coefficients.
                var dt=mat[r.ZoneId].Boundary.DurationSeconds[hour]/3600d;
                var outside=mat[r.ZoneId].Boundary.OutdoorAirTemperatureCelsius[hour];
                var generated=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(owner.Generation,
                    new EawHourlyGenerationRequest(dt,outside,r.GeneratedHeatKwh/dt,
                        r.SupplyC>0?r.SupplyC:owner.Curve.DesignSupplyTemperatureCelsius));
                if(!Near(generated.DeliveredHeatKilowattHours,r.GeneratedHeatKwh,1e-7)||
                   !Near(generated.ByGenerator.Single().CarrierInputKilowattHours,r.GeneratorCarrierKwh,1e-7)||
                   generated.ByGenerator.Single().GeneratorId!=r.GeneratorId)
                    throw Hold("INDEPENDENT_GENERATOR_CARRIER_SOURCE_MISMATCH");
                if(r.RoomHeatKwh>1e-8&&
                   !Near(r.FlowM3h*e.WaterVolumetricHeatCapacityKwhPerM3K*
                       (r.SupplyC-r.ReturnC)*r.EmitterOnHours,r.WaterExtractedKwh,2e-5))
                    throw Hold("WATER_RETURN_TEMPERATURE_CONSERVATION");
                maxResidual=Math.Max(maxResidual,Math.Abs(r.HourlyFirstLawResidualKwh));
                b.Append(hour).Append('|').Append(r.SystemId).Append('|')
                    .Append(r.ZoneId).Append('|').Append(r.GeneratorId).Append('|')
                    .Append(r.PumpId);
                foreach(var value in values)b.Append('|').Append(value.ToString("R",CultureInfo.InvariantCulture));
                b.Append('\n');
                if(hour>=start)
                {roomAnnual+=r.RoomHeatKwh;genAnnual+=r.GeneratedHeatKwh;
                 pumpAnnual+=r.PumpElectricityKwh;carrierAnnual+=r.GeneratorCarrierKwh;
                 if(r.Carrier==H5056EnergyCarrier.Electricity)genElectricAnnual+=r.GeneratorCarrierKwh;
                 else otherAnnual+=r.GeneratorCarrierKwh;}
            }
        }
        return new(n,annual,owners.Count,receipts.Count,roomAnnual,genAnnual,pumpAnnual,
            carrierAnnual,maxResidual,Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes(b.ToString()))).ToLowerInvariant(),false,
            "C4_EMITTER_PUMP_GENERATOR_ISO_SOURCE_ACCEPTED; H5050_H5059_AC_HOLD")
        {AnnualGeneratorElectricityKwh=genElectricAnnual,
         AnnualOtherGeneratorCarrierKwh=otherAnnual};
    }
}
