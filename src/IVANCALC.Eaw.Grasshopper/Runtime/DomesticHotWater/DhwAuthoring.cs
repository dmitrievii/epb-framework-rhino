using System.Globalization;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Opt-in potable demand authority for the ordinary shared generator. Outlet boundary only.</summary>
public static class DhwAuthoring
{
    public const string AutoSource="ZONE_MANAGER:REF15B3HF2:PROFILE_DAILY_OCCUPANCY";
    public const string ExplicitSource="ZONE_MANAGER:REF15B3HF2:EXPLICIT_LOCAL_CLOCK";
    public static DhwTankSource.DirectDemand Parse(string text)
    {
        var f=text.Split(';',StringSplitOptions.TrimEntries);
        var recover=f.Length is 11 or 19;
        var n=recover?f.Length-2:f.Length;
        if(n!=5&&n!=9&&n!=17)throw new ArgumentException("Enter cold °C; outlet °C; density kg/L; cp kWh/(kg K); AUTO or 24 comma-separated litres.");
        double N(string s)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var x)&&double.IsFinite(x)?x:throw new ArgumentException("Finite invariant-decimal values required.");
        var auto=string.Equals(f[4],"AUTO",StringComparison.OrdinalIgnoreCase);
        var draw=auto?null:Array.AsReadOnly(f[4].Split(',',StringSplitOptions.TrimEntries).Select(N).ToArray());
        if(!auto&&draw!.Count!=24)throw new ArgumentException("Exactly 24 local-clock litres required.");
        var result=new DhwTankSource.DirectDemand(new EawHourlyDhwDemand(N(f[0]),N(f[1]),draw,auto?AutoSource:ExplicitSource),N(f[2]),N(f[3]));
        if(n>=9)result=result with{Pipe=new(N(f[5]),N(f[6]),N(f[7]),N(f[8]))};
        if(n==17)result=result with{Circulation=new(f[9],N(f[10]),N(f[11]),N(f[12]),N(f[13]),N(f[14]),N(f[15]),Array.AsReadOnly(f[16].Split(',',StringSplitOptions.TrimEntries).Select(N).ToArray()))};
        if(recover){if(!f[n].StartsWith("RECOVER:",StringComparison.Ordinal))throw new ArgumentException("Use RECOVER:zone-id; convective fraction.");result=result with{Recovery=new(f[n][8..],N(f[n+1]))};}
        result.Validate();return result;
    }
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,string text)
    {
        var direct=Parse(text);
        if(plan.Systems is {} s && (s.PassiveAhuCoupling||AhuProfileSources.IsGroupAirOnly(s)) && s.Heating.Count==1 && s.Heating[0].Data?.ResolvedGenerationPlant?.Generators is {Count:1} gs && HeatingCoil.IsDistrictImport(gs[0]))
            return SharedDhw.Attach(plan,direct);
        var declaration=DhwOwnership.Resolve(plan);
        if(plan.IsPlaceholder||declaration?.Mode!="SHARED_HEATING_GENERATOR"||plan.Systems is not {} systems||systems.Heating.Count!=1||systems.Dhw.Count!=1||
           PhysicalGraphExecution.Select(plan)!=PhysicalGraphExecution.Route.None||plan.HebStudy is not null)
            throw DhwTankSource.Hold("ordinary direct DHW authoring requires one resolved building and one shared generator without competing monthly owner");
        var h=systems.Heating.Single().Data??throw DhwTankSource.Hold("missing heating owner");
        DhwServiceScope.Validate(plan,h);
        var item=systems.Dhw.Single();var data=item.Data??throw DhwTankSource.Hold("missing potable outlet");
        if(data.ResolvedHourlyDirectDhw is not null)throw DhwTankSource.Hold("competing potable draw declarations");
        var resolved=data with{ResolvedHourlyDirectDhw=direct};
        // Systems.ValueFingerprint seals the pre-existing normative static definitions.
        // The outlet source has no effect on that static contract. Hash it in the
        // Assignment Plan and hourly EPB Model (StageC explicitly hashes Direct).
        var next=systems with{Dhw=new[]{item with{Data=resolved,ValueFingerprint=EawFingerprint.Of(resolved)}}};
        _=DhwTankSource.ResolveDirect(next,h);
        if(direct.Recovery is {} r)
        {
            if(!plan.Rows.Any(x=>x.ZoneId==r.ZoneId))throw DhwTankSource.Hold("unknown recovery zone");
            // Location is projected at authoring, before the normative definition is sealed.
            if(data.AuthoredLossInput is not {} loss||loss.DistributionLocation!=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056PipeLocation.Conditioned||loss.RiserLocation!=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056PipeLocation.Conditioned)
                throw DhwTankSource.Hold("recoverable pipe requires matching conditioned H5056 location at authoring");
        }
        return plan with{Systems=next,ValueFingerprint=EawFingerprint.Of(new{Base=plan.ValueFingerprint,Direct=direct})};
    }
    internal static double[] ResolveProfileCalendar(DhwTankSource.DirectDemand direct,EawIso52016HourlyMaterialization mat,IEnumerable<string> zoneIds)
    {
        direct.Validate();
        if(direct.Demand.Provenance!=AutoSource||direct.Demand.AuthoredLitresPerStep is not null)throw DhwTankSource.Hold("profile authority not explicitly selected");
        var first=mat.InputsByZoneId.Values.First();var n=first.Boundary.Count;
        if(n==0||n%24!=0||first.InitializationHours%24!=0||first.InitializationHours+first.AnnualHours!=n)throw DhwTankSource.Hold("profile draw requires complete local-clock days");
        var ids=zoneIds.ToArray();if(ids.Length==0||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length)throw DhwTankSource.Hold("missing or duplicate potable recipient");
        var areas=mat.ResolvedModel.BuildingModel.Zones.ToDictionary(z=>z.ZoneId,z=>z.FloorAreaM2,StringComparer.Ordinal);
        var output=new double[n];
        foreach(var id in ids)
        {
            if(!mat.ResolvedModel.UseByZoneId.TryGetValue(id,out var use)||use.Profile is null||!areas.TryGetValue(id,out var area)||!double.IsFinite(area)||area<=0||
               !mat.OperatingStatesByZoneId.TryGetValue(id,out var states)||states.Count!=n)
                throw DhwTankSource.Hold("missing resolved daily usage profile, area or operating calendar for "+id);
            var rate=use.ProfileOverrides?.DailyDhwHeatDemandWhPerSquareMetre??use.Profile.DailyDhwHeatDemandWhPerSquareMetre;
            if(!double.IsFinite(rate)||rate<0)throw DhwTankSource.Hold("invalid daily DHW demand for "+id);
            for(int start=0;start<n;start+=24)
            {
                var weights=new double[24];
                for(int h=0;h<24;h++)
                {
                    var state=states[start+h];if(state.SourceHour1To24!=h+1)throw DhwTankSource.Hold("profile draw local-clock mismatch");
                    weights[h]=state.OccupancyFactor;
                }
                var draw=HourlyDomesticHotWaterDrawResolver.DistributeNormativeDailyEnergy(rate*area/1000,weights,direct.DensityKgPerL,direct.SpecificHeatKwhPerKgKelvin,direct.Demand.RequiredOutletCelsius-direct.Demand.ColdInletCelsius);
                for(int h=0;h<24;h++)output[start+h]+=draw[h];
            }
        }
        return output;
    }
}
