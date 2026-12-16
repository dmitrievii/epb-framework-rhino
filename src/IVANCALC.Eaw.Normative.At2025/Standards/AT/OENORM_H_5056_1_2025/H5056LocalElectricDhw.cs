using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using T=IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalService;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Independent instantaneous electric point-of-use DHW alongside gas
/// room/AHU heating. Native Eq8/21 prebalance, loss catalogue, §13 auxiliaries,
/// Eq38 and Eq54/16; no storage, pump, pipe or gas purchase is inferred.
/// The physical generator, electricity input and terminal-free water boundary
/// are bound to the exact zone. No generic gas/DHW dispatch guard is relaxed.</summary>
public static class H5056LocalElectricDhw
{
    public sealed record Device(ZoneId ZoneId,string GeneratorId,string CircuitId,string SourceId);
    public sealed record Input(EawUseZone Zone,ResolvedUsageProfile Profile,H5056HeatingDhwDefinition Definition,
        double ReferenceArea,Device Physical);
    public sealed record Receipt(Device Physical,double RatingKw,double RequiredNominalKw,
        H5056ZonePreBalanceResult PreBalance,H5056DhwLossDiagnostics Losses,MonthlyValues<EnergyKWh> GeneratorInlet,
        MonthlyValues<EnergyKWh> GenerationLoss,MonthlyValues<EnergyKWh> Electricity,MonthlyValues<EnergyKWh> Auxiliary,
        IReadOnlyList<double> RuntimeHours,IReadOnlyList<double> AvailableHours,string Source)
    {
        public bool SourceInputsClosed=>Losses.SourceClosed;
        public bool CapacityCompatible=>RequiredNominalKw<=RatingKw+1e-8&&RuntimeHours.Select((x,m)=>x<=AvailableHours[m]+1e-8).All(x=>x);
        public bool StatutoryAdmission=>false;
    }
    private static void Need(bool b,string detail){if(!b)throw new InvalidOperationException("MONTHLY-ELECTRIC-DHW-HOLD: "+detail);}
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    public static IReadOnlyList<Receipt> Calculate(EawTechnicalSystemModel graph,IReadOnlyList<Input> inputs,
        IReadOnlyList<double> outdoor)
    {
        Need(inputs.Count>0&&inputs.Select(x=>x.Zone.Id).Distinct().Count()==inputs.Count&&
            inputs.SelectMany(x=>new[]{x.Physical.GeneratorId,x.Physical.CircuitId}).Distinct(StringComparer.Ordinal).Count()==2*inputs.Count&&
            outdoor.Count==12&&outdoor.All(double.IsFinite),"complete distinct zone/device roster and monthly climate required");
        var expected=inputs.Select(x=>x.Physical.GeneratorId).ToHashSet(StringComparer.Ordinal);
        Need(graph.GeneratorUnits.Where(g=>g.Services.HasFlag(T.DomesticHotWater)).Select(g=>g.Id).ToHashSet(StringComparer.Ordinal).SetEquals(expected),
            "all DHW sources must be independent local electric devices");
        Need(graph.StorageUnits.All(s=>!s.Services.HasFlag(T.DomesticHotWater))&&
            graph.Emissions.All(e=>!e.Services.HasFlag(T.DomesticHotWater)),
            "no store or dummy DHW emission path admitted");
        var rows=new List<Receipt>();
        foreach(var i in inputs.OrderBy(i=>i.Zone.Id.Value,StringComparer.Ordinal))
        {
            var owner=i.Physical;var d=i.Definition;var profile=i.Profile;var zone=i.Zone;
            Need(owner.ZoneId==zone.Id&&d.ZoneId==zone.Id&&profile.Id==zone.UsageProfileId&&Text(owner.SourceId)&&
                Text(owner.GeneratorId)&&Text(owner.CircuitId)&&Text(d.SourceId)&&
                d.NativeGeneratorIdentity is {Kind:H5056GeneratorKind.Boiler,Carrier:H5056EnergyCarrier.NaturalGas,ServesHeating:true,ServesDhw:false} h&&
                h.ZoneId==zone.Id&&h.GeneratorId!=owner.GeneratorId&&d.GeneratorClassification is {GeneratorKind:H5056GeneratorKind.Boiler,Fuel:H5056EnergyCarrier.NaturalGas},
                "actual heating-only gas owner and independent zone-local DHW required");
            d.NativeGeneratorIdentity!.Validate();
            Need(d.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric}&&
                d.DhwTopology.GeneratorPhysicalId==owner.GeneratorId,"independent electric physical definition missing");
            var topology=d.DhwTopology!.Validate();var row=topology.LossInput;
            // WP04 explicitly authors zero lengths for all pipe sections, even when
            // DistributionAndRiserApplicable retains its default true. Zero lengths
            // (never null) are the physical authority; no default pipe is introduced.
            Need(row.ProjectDeclaredAndValidated&&!row.SourceTranscribed&&Text(row.Source)&&
                row.StorageType==H5056DhwStorageType.None&&!row.HasCirculation&&!row.StorageHasElectricImmersionHeater&&!row.StorageHasSolarRegister&&
                row.SystemUnitCount==1&&row.LocalStorageUnitCount is null&&row.GrossFloorAreaPerSystemSquareMetres is null&&
                row.DistributionLengthMetres==0&&row.RiserLengthMetres==0&&row.BranchLengthMetres==0&&
                row.CirculationDistributionLengthMetres==0&&row.CirculationRiserLengthMetres==0&&row.StorageVolumeLitres==0&&
                Enum.IsDefined(row.FittingType)&&Enum.IsDefined(row.AccountingType)&&row.UsageCategory==H5056DhwUsageCategory.OfficeRestaurantEducationRetail,
                "explicit instantaneous point-of-use DHW fitting/accounting and zero network/storage required");
            Need(profile.Group==UsageProfileGroup.NonResidential&&profile.DailyDhwHeatDemandWhPerSquareMetre>0&&
                double.IsFinite(i.ReferenceArea)&&i.ReferenceArea>0&&i.ReferenceArea<=zone.ConditionedGrossFloorAreaSquareMetres&&
                profile.DailyHeatingHours>0&&profile.DailyHeatingHours<=24,"positive actual profile/area/timebase required");
            var g=graph.GeneratorUnits.SingleOrDefault(x=>x.Id==owner.GeneratorId);
            Need(g is not null&&g.Services==T.DomesticHotWater&&g.Capabilities.Count==1&&
                g.Capabilities[0].Services==T.DomesticHotWater&&g.Capabilities[0].NominalOutputKilowatts is >0,
                "rated exclusive DHW device absent");
            var gen=g!;var cap=gen.Capabilities[0];var rating=cap.NominalOutputKilowatts!.Value;
            Need(double.IsFinite(rating)&&gen.Ports.Count(p=>p.Direction==EawEnergyPortDirection.Input&&p.Domain==EawEnergyDomain.Electrical&&
                p.Medium==EawTransferMedium.Electricity&&p.Services.HasFlag(T.DomesticHotWater))==1&&
                gen.Ports.Where(p=>p.Direction==EawEnergyPortDirection.Input).All(p=>p.Domain==EawEnergyDomain.Electrical&&p.Medium==EawTransferMedium.Electricity),
                "exclusive electric carrier port required");
            var plants=graph.Plants.Where(p=>p.GeneratorUnitIds.Contains(gen.Id)).ToArray();
            Need(plants.Length==1&&plants[0].Services==T.DomesticHotWater&&plants[0].GeneratorUnitIds.Count==1&&
                plants[0].StorageUnitIds.Count==0&&plants[0].CircuitIds.Count==1&&plants[0].CircuitIds[0]==owner.CircuitId,"one local DHW plant/physical service boundary required");
            var c=graph.Circuits.SingleOrDefault(c=>c.Id==owner.CircuitId);
            // The ordinary canonical graph stores the physical generator scope and
            // detailed zone separately. Both must match the declared local device.
            Need(c is not null&&c.TechnologyId=="DHW.DIRECT_SERVICE_BOUNDARY"&&
                c.Services==T.DomesticHotWater&&c.Medium==EawTransferMedium.Water&&
                c.ScopeReferenceId==owner.GeneratorId&&c.DetailedModelId==zone.Id.Value&&
                c.Ports.Count==1&&c.Ports[0].Direction==EawEnergyPortDirection.Input,
                "direct draw service boundary must bind the actual generator and zone without dummy emitter");
            var circuit=c!;
            Need(gen.Ports.Count(p=>p.Id==cap.OutputPortId&&p.Direction==EawEnergyPortDirection.Output&&p.Medium==EawTransferMedium.Water&&p.Services==T.DomesticHotWater)==1&&
                graph.Connections.Count(e=>e.ToPortId==circuit.Ports[0].Id)==1&&
                graph.Connections.Count(e=>e.FromPortId==cap.OutputPortId)==1&&
                graph.Connections.Any(e=>e.FromPortId==cap.OutputPortId&&e.ToPortId==circuit.Ports[0].Id&&e.Services==T.DomesticHotWater),
                "no unique direct DHW source-to-service connection");
            var pre=new H5056HeatingDhwCalculator().CalculateZonePreBalance(zone,profile,i.ReferenceArea,d);
            var days=profile.MonthlyUsageDays.ToArray();
            var loss=H5056DhwLossCalculator.Calculate(d.Preset,row,pre.GrossFloorAreaSquareMetres,pre.ReferenceFloorAreaSquareMetres,
                days,profile.DailyHeatingHours,outdoor,profile.HeatingSetpointCelsius);
            Need(loss.SourceClosed&&loss.DistributionLosses.AnnualSum==0&&loss.StorageLosses.AnnualSum==0&&
                Enumerable.Range(0,12).All(m=>Near(loss.RecoverableLosses[m],pre.RecoverableDhwLossesKilowattHours[m])),
                "native DHW loss/prebalance mismatch");
            // Instantaneous resistance device has no hydronic charging/circulation
            // pump or combustion auxiliary; retain the native §13 calculator.
            var auxRow=new H5056AuxiliaryEnergyInput(1,false,false,false,false,false,false,false,
                H5056AuxiliaryBurnerFanType.None,H5056AuxiliaryBiomassFeedType.None,H5056AuxiliaryComponentAge.From2004,true,topology.SourceId+"; installed instantaneous electric device, no auxiliaries");
            var aux=H5056AuxiliaryEnergyCalculator.CalculatePreGenerationDhw(auxRow,row,pre,profile,days);
            var electricityAux=V(m=>aux.DhwDistributionAuxiliary[m]+aux.DhwStorageAuxiliary[m]+aux.DhwHeatExchangerAuxiliary[m]);
            Need(electricityAux.AnnualSum==0,"unexpected DHW pump energy");
            var inlet=V(m=>K.Eq38RequiredDhwEnergy(pre.UsefulDhwHeatDemandKilowattHours[m],loss.EmissionLosses[m],loss.DistributionLosses[m],
                loss.StorageLosses[m],0,0,aux.DhwDistributionAuxiliary[m],aux.DhwHeatExchangerAuxiliary[m]));
            var generation=V(m=>K.Eq54DirectElectricDhwGenerationLoss(inlet[m]));
            var purchase=V(m=>K.Eq16MonthlyDhwHeatingEnergyDemand(pre.UsefulDhwHeatDemandKilowattHours[m],
                loss.EmissionLosses[m]+loss.DistributionLosses[m]+loss.StorageLosses[m]+generation[m],0,0,0,0));
            Need(Enumerable.Range(0,12).All(m=>N(purchase[m])&&Near(purchase[m],inlet[m]+generation[m])),"electric DHW carrier balance");
            var required=K.Eq44DhwNominalPowerWithoutStorage(i.ReferenceArea,profile.DailyDhwHeatDemandWhPerSquareMetre);
            var runtime=Enumerable.Range(0,12).Select(m=>inlet[m]/rating).ToArray();
            var available=days.Select(x=>x*profile.DailyHeatingHours).ToArray();
            var result=new Receipt(owner,rating,required,pre,loss,inlet,generation,purchase,electricityAux,runtime,available,
                topology.SourceId+"; Eq8/21/38/44/54/16; capacity check, not an instantaneous draw-profile simulation");
            Need(result.CapacityCompatible,"independent DHW rating/timebase insufficient");
            rows.Add(result);
        }
        Need(graph.Circuits.Where(c=>c.Services.HasFlag(T.DomesticHotWater)).Select(c=>c.Id).ToHashSet(StringComparer.Ordinal)
            .SetEquals(inputs.Select(x=>x.Physical.CircuitId)),"competing DHW network");
        return rows.AsReadOnly();
    }
}
