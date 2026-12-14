using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Epb.Iso52016;

/// <summary>
/// WP-05 research/qualification kernel: physically unique massive interzone walls shared by multiple
/// zone air balances. Based on EN ISO 52016-1:2017 6.5.6.3 (39)-(40), 6.5.7 (43)-(47),
/// 6.4.7 and Annex D.2. This monolithic coupling is an ALTERNATIVE to Annex D.2's
/// previous-hour adjacent-surface boundary. Qualification under 6.5.6.3 and 7.2-7.3 is pending;
/// it is NOT the full hourly Calculate execution route (external envelope/controls/ventilation are excluded).
/// </summary>
public static class Iso52016SharedInterzoneNetwork
{
    public sealed record Zone(
        string Id,
        double AirHeatCapacityJoulesPerKelvin,
        double InternalGainsConvectiveFraction = 0.4,
        double HeatingCoolingConvectiveFraction = 0.4);

    /// <summary>A partition exists ONCE in the model: its capacitance is NOT repeated per face.</summary>
    public sealed record Wall(
        string PhysicalWallId,
        string ZoneA,
        string ZoneB,
        double AreaSquareMetres,
        double ComponentThermalResistanceSquareMetreKelvinPerWatt,
        double ArealHeatCapacityJoulesPerSquareMetreKelvin,
        Iso52016MassDistributionClass MassDistribution = Iso52016MassDistributionClass.D,
        double ConvectiveCoefficientA = 4,
        double ConvectiveCoefficientB = 4,
        double RadiativeCoefficientA = 4,
        double RadiativeCoefficientB = 4)
    {
        /// <summary>Optional layer-exact finite-volume thermal state, ordered ZoneA to ZoneB; no second physical mass inventory.</summary>
        public Iso52016LayeredWallDiscretization? LayeredDiscretization { get; init; }
    }

    public sealed record Hour(
        double DurationSeconds,
        IReadOnlyDictionary<string,double> InternalGainsWatts,
        IReadOnlyDictionary<string,double> DeliveredHvacWatts,
        IReadOnlyDictionary<string,double>? OtherBoundaryHeatWatts = null)
    {
        /// <summary>Optional independently validated Dirichlet temperature fixture, NOT the normal HVAC dispatcher.
        /// Additional ideal convective HVAC is solved from the air-node first law, never invented silently.</summary>
        public IReadOnlyDictionary<string,double>? PrescribedAirTemperatureCelsius { get; init; }
    }

    public sealed record State(
        IReadOnlyDictionary<string,double> AirTemperatureCelsius,
        IReadOnlyDictionary<string,IReadOnlyList<double>> WallNodeTemperatureCelsius);

    public sealed record HourResult(
        State State,
        IReadOnlyDictionary<string,double> MeanRadiantTemperatureCelsius,
        IReadOnlyDictionary<string,double> NetWallToZoneConvectiveWatts,
        double PhysicalStoredEnergyJoules,
        double TotalExternalAndGeneratedEnergyJoules,
        double CumulativeEnergyBalanceResidualJoules,
        double HourEnergyBalanceResidualJoules)
    {
        public IReadOnlyDictionary<string,double>? PrescribedTemperatureHvacWatts { get; init; }
    }

    public sealed record Result(
        IReadOnlyList<HourResult> Hours,
        double InitialStoredEnergyJoules,
        double PhysicalWallHeatCapacityJoulesPerKelvin,
        double LastEnergyBalanceResidualJoules);

    private sealed record Surface(int WallIndex,int NodeIndex,double Area,double Hci,double Hri);

    public static Result Calculate(
        IReadOnlyList<Zone> zones,
        IReadOnlyList<Wall> walls,
        IReadOnlyList<Hour> hours,
        double InitialTemperatureCelsius=20,
        State? InitialState=null)
    {
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(walls);
        ArgumentNullException.ThrowIfNull(hours);
        if(zones.Count<2 || walls.Count==0 || hours.Count==0)throw new ArgumentException("WP05 shared-wall kernel requires at least two zones, one physical wall and an hour.");
        if(!double.IsFinite(InitialTemperatureCelsius))throw new ArgumentOutOfRangeException(nameof(InitialTemperatureCelsius));
        var ids=zones.Select(z=>z.Id).ToArray();
        if(ids.Any(string.IsNullOrWhiteSpace)||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length)
            throw new ArgumentException("Zone identifiers must be nonblank and unique.");
        var index=ids.Select((id,i)=>(id,i)).ToDictionary(x=>x.id,x=>x.i,StringComparer.Ordinal);
        foreach(var z in zones)
        {
            Positive(z.AirHeatCapacityJoulesPerKelvin,"zone air heat capacity");
            Fraction(z.InternalGainsConvectiveFraction,"gain convective fraction");
            Fraction(z.HeatingCoolingConvectiveFraction,"HVAC convective fraction");
        }
        if(walls.Any(w=>string.IsNullOrWhiteSpace(w.PhysicalWallId)) ||
            walls.Select(w=>w.PhysicalWallId).Distinct(StringComparer.Ordinal).Count()!=walls.Count)
            throw new ArgumentException("Every shared partition must have a unique physical wall ID.");
        foreach(var w in walls)
        {
            if(w.ZoneA==w.ZoneB || !index.ContainsKey(w.ZoneA)||!index.ContainsKey(w.ZoneB))
                throw new ArgumentException("Shared partition must reference two distinct existing zones: "+w.PhysicalWallId);
            Positive(w.AreaSquareMetres,"shared wall area");
            Positive(w.ComponentThermalResistanceSquareMetreKelvinPerWatt,"wall component resistance");
            NonNegative(w.ArealHeatCapacityJoulesPerSquareMetreKelvin,"wall areal capacity");
            Positive(w.ConvectiveCoefficientA,"surface convection A");
            Positive(w.ConvectiveCoefficientB,"surface convection B");
            NonNegative(w.RadiativeCoefficientA,"surface radiation A");
            NonNegative(w.RadiativeCoefficientB,"surface radiation B");
        }
        var surfaces=new List<Surface>[zones.Count];
        for(var i=0;i<zones.Count;i++)surfaces[i]=new List<Surface>();
        for(var w=0;w<walls.Count;w++)
        {
            var wall=walls[w];
            var endNode=wall.LayeredDiscretization?.NodeArealCapacitiesJoulesPerSquareMetreKelvin.Count-1 ?? 4;
            surfaces[index[wall.ZoneA]].Add(new(w,0,wall.AreaSquareMetres,wall.ConvectiveCoefficientA,wall.RadiativeCoefficientA));
            surfaces[index[wall.ZoneB]].Add(new(w,endNode,wall.AreaSquareMetres,wall.ConvectiveCoefficientB,wall.RadiativeCoefficientB));
        }
        if(surfaces.Any(s=>s.Count==0))throw new ArgumentException("Every tested zone needs at least one wall surface. Exterior elements belong to the full solver, not this qualification kernel.");
        var offsets=new int[walls.Count];
        var next=zones.Count;
        for(var w=0;w<walls.Count;w++)
        {
            offsets[w]=next;
            next+=walls[w].LayeredDiscretization?.NodeArealCapacitiesJoulesPerSquareMetreKelvin.Count??5;
        }
        var n=next;
        int WallNode(int w,int node)=>offsets[w]+node;
        var previous=new double[n];
        for(var i=0;i<zones.Count;i++)previous[i]=InitialState is null?InitialTemperatureCelsius:
            InitialState.AirTemperatureCelsius.TryGetValue(ids[i],out var t) && double.IsFinite(t)?t:throw new ArgumentException("Initial state missing zone "+ids[i]);
        var capacity=new double[walls.Count][];
        var conduction=new double[walls.Count][];
        var physicalWallCapacity=0d;
        for(var w=0;w<walls.Count;w++)
        {
            var wall=walls[w];
            if(wall.LayeredDiscretization is { } layered)
            {
                layered.Validate(wall.ArealHeatCapacityJoulesPerSquareMetreKelvin,wall.ComponentThermalResistanceSquareMetreKelvinPerWatt);
                capacity[w]=layered.NodeArealCapacitiesJoulesPerSquareMetreKelvin.ToArray();
                conduction[w]=layered.InterNodeConductancesWattsPerSquareMetreKelvin.ToArray();
            }
            else
            {
                capacity[w]=Iso52016HourlyNodeProperties.OpaqueNodeHeatCapacitiesEq44To47(wall.ArealHeatCapacityJoulesPerSquareMetreKelvin,wall.MassDistribution).ToArray();
                conduction[w]=Iso52016HourlyNodeProperties.OpaqueNodeConductancesEq43(wall.ComponentThermalResistanceSquareMetreKelvinPerWatt).ToArray();
            }
            // This is a physical inventory: one A * areal C per PairId, NEVER one per zone face.
            physicalWallCapacity+=wall.AreaSquareMetres*capacity[w].Sum();
            for(var j=0;j<capacity[w].Length;j++)previous[WallNode(w,j)]=InitialState is null?InitialTemperatureCelsius:
                InitialState.WallNodeTemperatureCelsius.TryGetValue(wall.PhysicalWallId,out var nodeTemps) &&
                nodeTemps.Count==capacity[w].Length && nodeTemps.All(double.IsFinite)?nodeTemps[j]:
                    throw new ArgumentException("Initial state has missing/mismatched nodes for wall "+wall.PhysicalWallId);
        }
        double Stored(double[] v)
        {
            var energy=0d;
            for(var z=0;z<zones.Count;z++)energy+=zones[z].AirHeatCapacityJoulesPerKelvin*v[z];
            for(var w=0;w<walls.Count;w++)for(var j=0;j<capacity[w].Length;j++)
                energy+=walls[w].AreaSquareMetres*capacity[w][j]*v[WallNode(w,j)];
            return energy;
        }
        var firstEnergy=Stored(previous);
        var lastEnergy=firstEnergy;
        var acceptedEnergy=0d;
        var output=new List<HourResult>(hours.Count);
        foreach(var hour in hours)
        {
            Positive(hour.DurationSeconds,"time-step duration");
            ValidKeys(hour.InternalGainsWatts,index,"internal gains");
            ValidKeys(hour.DeliveredHvacWatts,index,"delivered HVAC");
            if(hour.OtherBoundaryHeatWatts is not null)ValidKeys(hour.OtherBoundaryHeatWatts,index,"other boundary power");
            if(hour.PrescribedAirTemperatureCelsius is not null)
                ValidKeys(hour.PrescribedAirTemperatureCelsius,index,"prescribed air temperature");
            var matrix=new double[n,n];
            var b=new double[n];
            var power=0d;
            for(var z=0;z<zones.Count;z++)
            {
                var zone=zones[z];
                var gains=Get(hour.InternalGainsWatts,zone.Id);
                var hvac=Get(hour.DeliveredHvacWatts,zone.Id);
                var other=hour.OtherBoundaryHeatWatts is null?0:Get(hour.OtherBoundaryHeatWatts,zone.Id);
                power+=gains+hvac+other;
                matrix[z,z]+=zone.AirHeatCapacityJoulesPerKelvin/hour.DurationSeconds;
                b[z]+=zone.AirHeatCapacityJoulesPerKelvin/hour.DurationSeconds*previous[z]+zone.InternalGainsConvectiveFraction*gains+zone.HeatingCoolingConvectiveFraction*hvac+other;
                var area=surfaces[z].Sum(s=>s.Area);
                foreach(var s in surfaces[z])
                {
                    var col=WallNode(s.WallIndex,s.NodeIndex);
                    var surfaceConvectiveConductance=s.Area*s.Hci;
                    matrix[z,z]+=surfaceConvectiveConductance;
                    matrix[z,col]-=surfaceConvectiveConductance;
                    matrix[col,col]+=surfaceConvectiveConductance;
                    matrix[col,z]-=surfaceConvectiveConductance;
                    // Radiant fraction of gains is distributed according to room-facing surface area.
                    b[col]+=s.Area/area*((1-zone.InternalGainsConvectiveFraction)*gains+
                        (1-zone.HeatingCoolingConvectiveFraction)*hvac);
                }
                // Conservative symmetric approximation to long-wave exchanges. No air-node radiation source.
                for(var i=0;i<surfaces[z].Count;i++)for(var j=i+1;j<surfaces[z].Count;j++)
                {
                    var si=surfaces[z][i];var sj=surfaces[z][j];
                    var h=si.Area*sj.Area/area*(si.Hri+sj.Hri)/2d;
                    var u=WallNode(si.WallIndex,si.NodeIndex);var v=WallNode(sj.WallIndex,sj.NodeIndex);
                    matrix[u,u]+=h;matrix[v,v]+=h;matrix[u,v]-=h;matrix[v,u]-=h;
                }
            }
            for(var w=0;w<walls.Count;w++)
            {
                var aw=walls[w].AreaSquareMetres;
                for(var j=0;j<capacity[w].Length;j++)
                {
                    var row=WallNode(w,j);
                    var c=aw*capacity[w][j]/hour.DurationSeconds;
                    matrix[row,row]+=c;
                    b[row]+=c*previous[row];
                }
                for(var j=0;j<conduction[w].Length;j++)
                {
                    var u=WallNode(w,j);var v=WallNode(w,j+1);var h=aw*conduction[w][j];
                    matrix[u,u]+=h;matrix[v,v]+=h;matrix[u,v]-=h;matrix[v,u]-=h;
                }
            }
            // Prescribed zone air temperatures are an explicit independent physical test boundary.
            // Replace only their AIR node equations; wall rows remain fully coupled.
            if(hour.PrescribedAirTemperatureCelsius is { } prescribed)
                foreach(var (zoneId,tempC) in prescribed)
                {
                    var z=index[zoneId];
                    for(var j=0;j<n;j++)matrix[z,j]=0d;
                    matrix[z,z]=1d;
                    b[z]=tempC;
                }
            var solved=Iso52016HourlySolver.SolveLinearSystem(matrix,b);
            if(solved.Any(x=>!double.IsFinite(x)))throw new InvalidOperationException("WP05 solver returned nonfinite temperature.");
            // The constrained air node has an unreported ideal source unless reconstructed
            // from its discrete first law; omit it and the global wall-energy audit becomes false.
            var thermostat=new Dictionary<string,double>(StringComparer.Ordinal);
            if(hour.PrescribedAirTemperatureCelsius is not null)
                foreach(var (zoneId,_) in hour.PrescribedAirTemperatureCelsius)
                {
                    var z=index[zoneId];var zone=zones[z];
                    var convection=surfaces[z].Sum(x=>x.Area*x.Hci*(solved[WallNode(x.WallIndex,x.NodeIndex)]-solved[z]));
                    var knownConv=zone.InternalGainsConvectiveFraction*Get(hour.InternalGainsWatts,zoneId)+
                        zone.HeatingCoolingConvectiveFraction*Get(hour.DeliveredHvacWatts,zoneId)+
                        (hour.OtherBoundaryHeatWatts is null?0:Get(hour.OtherBoundaryHeatWatts,zoneId));
                    var ideal=zone.AirHeatCapacityJoulesPerKelvin*(solved[z]-previous[z])/hour.DurationSeconds-convection-knownConv;
                    thermostat.Add(zoneId,ideal);
                    power+=ideal;
                }
            acceptedEnergy+=power*hour.DurationSeconds;
            var energy=Stored(solved);
            var hourResidual=energy-lastEnergy-power*hour.DurationSeconds;
            var residual=energy-firstEnergy-acceptedEnergy;
            var air=ids.Select((id,z)=>(id,v:solved[z])).ToDictionary(x=>x.id,x=>x.v,StringComparer.Ordinal);
            var wallStates=walls.Select((w,k)=>(w.PhysicalWallId,v:(IReadOnlyList<double>)Array.AsReadOnly(
                Enumerable.Range(0,capacity[k].Length).Select(i=>solved[WallNode(k,i)]).ToArray())))
                .ToDictionary(x=>x.PhysicalWallId,x=>x.v,StringComparer.Ordinal);
            var mrt=ids.Select((id,z)=>(id,v:surfaces[z].Sum(s=>s.Area*solved[WallNode(s.WallIndex,s.NodeIndex)])/surfaces[z].Sum(s=>s.Area)))
                .ToDictionary(x=>x.id,x=>x.v,StringComparer.Ordinal);
            var conv=ids.Select((id,z)=>(id,v:surfaces[z].Sum(s=>s.Area*s.Hci*(solved[WallNode(s.WallIndex,s.NodeIndex)]-solved[z]))))
                .ToDictionary(x=>x.id,x=>x.v,StringComparer.Ordinal);
            output.Add(new HourResult(new(air,wallStates),mrt,conv,energy,acceptedEnergy,residual,hourResidual)
                {PrescribedTemperatureHvacWatts=thermostat.Count==0?null:thermostat});
            previous=solved;lastEnergy=energy;
        }
        return new(output,firstEnergy,physicalWallCapacity,output[^1].CumulativeEnergyBalanceResidualJoules);
    }

    private static void Positive(double value,string name)
    {
        if(!double.IsFinite(value)||value<=0)throw new ArgumentOutOfRangeException(name);
    }
    private static void NonNegative(double value,string name)
    {
        if(!double.IsFinite(value)||value<0)throw new ArgumentOutOfRangeException(name);
    }
    private static void Fraction(double value,string name)
    {
        if(!double.IsFinite(value)||value<0||value>1)throw new ArgumentOutOfRangeException(name);
    }
    private static double Get(IReadOnlyDictionary<string,double> d,string key)=>d.TryGetValue(key,out var v)?v:0d;
    private static void ValidKeys(IReadOnlyDictionary<string,double> d,Dictionary<string,int> zones,string name)
    {
        if(d is null)throw new ArgumentNullException(name);
        foreach(var (key,value) in d)
            if(!zones.ContainsKey(key) || !double.IsFinite(value))throw new ArgumentException("Invalid zone or nonfinite "+name+": "+key);
    }
}
