using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using K = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using B = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>One building DHW network/tank; thermal recovery is posted to the actual
/// heat destination, not the energy cost allocation. No zone-local branches in this lane.
/// The preset value in the legacy result contract is a label, never an input lookup.</summary>
public static class H5056SharedMonthlyDhwPreBalance
{
    // A zone outlet owns only emission properties. Network and storage remain common.
    public sealed record Outlet(H5056DhwFittingType? Fitting,H5056DhwAccountingType? Accounting)
    {
        public void Validate(){if((Fitting is null&&Accounting is null)||(Fitting.HasValue&&!Enum.IsDefined(Fitting.Value))||(Accounting.HasValue&&!Enum.IsDefined(Accounting.Value)))throw new ArgumentException("Invalid local DHW outlet properties.");}
    }
    internal static H5056DhwLossDiagnostics WithLocalEmission(H5056DhwLossDiagnostics common,MonthlyValues<EnergyKWh> emission)=>common with{
        EmissionLosses=emission,RecoverableLosses=V(m=>K.Eq21RecoverableDhwLosses(emission[m],common.ConditionedDistributionLosses[m]+common.BranchTemperatureChangeLosses[m],common.ConditionedStorageLosses[m],0)),SourceClosed=false,Source=common.Source+"; REF14C3 zone-resolved outlet properties"};
    public sealed record ZoneInput(ZoneId Id, UsageProfileId Profile, double GrossArea, double ReferenceArea);
    public sealed record Result(B.Topology Topology,H5056DhwLossDiagnostics Common,H5056DhwPreBalanceResult Transfer,
        IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>> LocalEmission);
    internal sealed record NetworkReceipt(B.NetworkIdentity Identity,H5056DhwLossDiagnostics Common,
        H5056DhwPreBalanceResult Transfer,IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>> LocalEmission);
    private static readonly double[] Days={31,28,31,30,31,30,31,31,30,31,30,31};
    private static void Require(bool ok,string detail){if(!ok)throw new InvalidOperationException("REF9L-HOLD: "+detail);}
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool P(double x)=>N(x)&&x>0;
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    public static Result Calculate(EawBuildingOwnershipView owner,string buildingId,B.CommonPhysical physical,
        IReadOnlyList<ZoneInput> zones,IReadOnlyList<double> usageDays,double dailyDhwWh,double dailyHours,
        double roomCelsius,IReadOnlyList<double> outdoor,IReadOnlyDictionary<ZoneId,Outlet>? outlets=null)
    {
        var zoneIds=zones.Select(z=>z.Id).ToArray();
        var topology=B.ResolveTopology(owner,buildingId,zoneIds);
        var receipt=CalculateNetwork(B.Identify(topology,zoneIds),physical,zones,usageDays,dailyDhwWh,dailyHours,
            roomCelsius,outdoor,H5056DhwStorageType.IndirectPost1994,outlets);
        return new(topology,receipt.Common,receipt.Transfer,receipt.LocalEmission);
    }

    // DHW loss/recovery depends on the physical network and declared storage
    // technology, not the equipment operator that will subsequently supply heat.
    internal static NetworkReceipt CalculateNetwork(B.NetworkIdentity topology,B.CommonPhysical physical,
        IReadOnlyList<ZoneInput> zones,IReadOnlyList<double> usageDays,double dailyDhwWh,double dailyHours,
        double roomCelsius,IReadOnlyList<double> outdoor,H5056DhwStorageType storageType,
        IReadOnlyDictionary<ZoneId,Outlet>? outlets=null)
    {
        var ids=zones.Select(z=>z.Id).ToHashSet();
        Require(ids.Count>0&&ids.Count==zones.Count&&topology.Zones.Count==ids.Count&&ids.SetEquals(topology.Zones),
            "exact DHW physical zone roster required");
        Require(zones.All(z=>P(z.GrossArea)&&P(z.ReferenceArea)&&z.GrossArea>=z.ReferenceArea&&Text(z.Profile.Value)),"invalid zone area or usage identity");
        Require(usageDays.Count==12&&usageDays.Select((d,m)=>N(d)&&d<=Days[m]).All(x=>x)&&N(dailyDhwWh)&&P(dailyHours)&&dailyHours<=24&&double.IsFinite(roomCelsius)&&outdoor.Count==12&&outdoor.All(double.IsFinite),"invalid common DHW calendar or temperature");
        Require(outlets is null||outlets.Keys.All(ids.Contains),"unknown local DHW outlet zone");
        if(outlets is not null)foreach(var outlet in outlets.Values)outlet.Validate();
        var d=physical.DhwNetwork;
        bool Location(H5056PipeLocation l)=>l is H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned;
        Require(d.SystemUnitCount==1&&d.LocalStorageUnitCount is null&&d.GrossFloorAreaPerSystemSquareMetres is null&&d.StorageType==storageType&&!d.StorageHasElectricImmersionHeater&&!d.StorageHasSolarRegister&&d.DistributionAndRiserApplicable&&Location(d.DistributionLocation)&&Location(d.RiserLocation)&&Location(d.StorageLocation)&&d.BranchLengthMetres==0&&d.StorageVolumeLitres is double litres&&P(litres)&&Text(d.Source),"single common indirect tank with explicit dimensions; local branches excluded");
        Require(new[]{d.DistributionLengthMetres,d.RiserLengthMetres,d.CirculationDistributionLengthMetres,d.CirculationRiserLengthMetres}.All(x=>x.HasValue&&N(x.Value)),"explicit common DHW lengths required");
        foreach(var c in new[]{physical.HeatingCircuit,physical.DhwCircuit,physical.DhwStorage})
        {
            Require(Text(c.Source)&&c.Shares.Count>0&&c.Shares.Select(s=>s.ZoneId).Distinct().Count()==c.Shares.Count&&c.Shares.All(s=>ids.Contains(s.ZoneId)&&N(s.Fraction))&&Near(c.Shares.Sum(s=>s.Fraction),1),"conservative accounting shares required");
            Require(c.HeatRecipient is not ZoneId recipient||ids.Contains(recipient),"unknown physical heat destination");
        }
        const H5056HeatingDhwPreset label=H5056HeatingDhwPreset.EfhGasCombination70_55;
        var dd=H5056DhwLossCalculator.Calculate(label,d,zones.Sum(z=>z.GrossArea),zones.Sum(z=>z.ReferenceArea),usageDays,dailyHours,outdoor,roomCelsius);
        Require(dd.ConditionedDistributionLosses.AnnualSum==0||physical.DhwCircuit.HeatRecipient.HasValue,"conditioned network requires a thermal zone destination");
        Require(dd.ConditionedStorageLosses.AnnualSum==0||physical.DhwStorage.HeatRecipient.HasValue,"conditioned tank requires a thermal zone destination");
        var emit=new Dictionary<ZoneId,MonthlyValues<EnergyKWh>>();var results=new List<H5056ZonePreBalanceResult>();
        foreach(var z in zones)
        {
            Outlet? outlet=null;outlets?.TryGetValue(z.Id,out outlet);
            var fitting=H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(outlet?.Fitting??d.FittingType);
            var accounting=H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(outlet?.Accounting??d.AccountingType);
            var emission=V(m=>K.Eq28MonthlyDhwEmissionLoss(fitting,accounting,z.ReferenceArea,usageDays[m],dailyHours));
            emit.Add(z.Id,emission);
            var network=physical.DhwCircuit.HeatRecipient==z.Id?dd.ConditionedDistributionLosses:MonthlyValues<EnergyKWh>.Zero;
            var store=physical.DhwStorage.HeatRecipient==z.Id?dd.ConditionedStorageLosses:MonthlyValues<EnergyKWh>.Zero;
            var recovery=V(m=>K.Eq21RecoverableDhwLosses(emission[m],network[m],store[m],0));
            var useful=V(m=>K.Eq8MonthlyUsefulDhw(dailyDhwWh,z.GrossArea,usageDays[m]));
            var hours=usageDays.Sum()*dailyHours;
            double Equivalent(double energy)=>hours>0?energy*1000/hours:0;
            var ep=(fitting+accounting)*z.ReferenceArea;
            var breakdown=new H5056RecoverableDhwBreakdown(z.ReferenceArea,ep,0,Equivalent(network.AnnualSum),store.AnnualSum,ep+Equivalent(network.AnnualSum+store.AnnualSum),dd.StorageMeanTemperatureCelsius,dailyHours,$"distribution={d.DistributionInsulation}; riser={d.RiserInsulation}",d.BranchMaterial.ToString(),dd.BranchTemperatureChangeLossWattsPerMetre,dd.DistributionPipeHeatEmissionWattsPerMetreKelvin,dd.DistributionEquivalentLengthFactor)
                {PipeSourceOwnership="REF9L shared physical DHW: conditioned network and tank losses posted once at explicit host; cost shares not used for heat"};
            results.Add(new(z.Id,z.Profile,label,z.GrossArea,z.ReferenceArea,useful,recovery,breakdown,$"REF9L:{topology.DhwCircuitId}/{topology.DhwStorageId}; {d.Source}"));
        }
        if(outlets is {Count:>0})dd=WithLocalEmission(dd,V(m=>emit.Values.Sum(v=>v[m])));
        for(int m=0;m<12;m++)Require(Near(emit.Values.Sum(v=>v[m]),dd.EmissionLosses[m])&&Near(results.Sum(z=>z.RecoverableDhwLossesKilowattHours[m]),dd.RecoverableLosses[m]),"shared pre-balance conservation");
        return new(topology,dd,new(results.AsReadOnly(),Array.Empty<Diagnostic>()),new System.Collections.ObjectModel.ReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>>(emit));
    }

    /// <summary>Final settlement must use exactly the same DHW boundary as the B8110 pre-balance.</summary>
    public static void VerifyFinal(Result pre,B.Result final)
    {
        VerifyNetwork(new(B.Identify(pre.Topology,pre.Transfer.Zones.Select(z=>z.ZoneId).ToArray()),
            pre.Common,pre.Transfer,pre.LocalEmission),final.Boundary,final.Components.DhwDiagnostics,final.Components.Zones);
    }

    internal static void VerifyNetwork(NetworkReceipt pre,B.Bound boundary,H5056DhwLossDiagnostics dd,
        IReadOnlyList<H5056SharedMonthlyMaterialization.ZoneBalance> balances)
    {
        Require(pre.Identity.PlantId==boundary.PlantId&&pre.Identity.GeneratorId==boundary.GeneratorId&&
            pre.Identity.DhwCircuitId==boundary.Physical.DhwCircuit.Id&&pre.Identity.DhwStorageId==boundary.Physical.DhwStorage.Id&&
            pre.Identity.HeatingCircuitId==boundary.Physical.HeatingCircuit.Id&&
            pre.Identity.HeatingBufferId==boundary.Physical.Buffer?.Boundary.Id,"pre/post equipment identity changed");
        Require(boundary.Zones.Count==pre.Transfer.Zones.Count&&balances.Count==pre.Transfer.Zones.Count,"pre/post zone roster changed");
        for(int m=0;m<12;m++)
        {
            Require(Near(pre.Common.DistributionLosses[m],dd.DistributionLosses[m])&&Near(pre.Common.StorageLosses[m],dd.StorageLosses[m])&&Near(pre.Common.EmissionLosses[m],dd.EmissionLosses[m]),"pre/post DHW physical boundary changed");
            foreach(var z in pre.Transfer.Zones)
            {
                var b=boundary.Zones.Single(x=>x.ZoneId==z.ZoneId);
                var r=balances.Single(x=>x.ZoneId==z.ZoneId);
                Require(Near(b.UsefulDhw[m],z.UsefulDhwHeatDemandKilowattHours[m])&&Near(b.DhwEmission[m],pre.LocalEmission[z.ZoneId][m])&&Near(r.RecoverableDhw[m],z.RecoverableDhwLossesKilowattHours[m]),"pre/post zone DHW transfer changed");
            }
        }
    }
}
