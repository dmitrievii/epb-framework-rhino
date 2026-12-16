namespace IVANCALC.Eaw.Core.TechnicalSystems;

/// <summary>Provider-neutral dispatch primitives at an already resolved service
/// inlet and operating interval. The caller owns topology, eligibility, the
/// strategy and the numerical timebase. Available energy is an explicit bound,
/// not an inferred rating. No conversion loss, COP, fuel, storage or national
/// admission is calculated here. Proportional accounting is not physical capacity
/// dispatch and must never be treated as evidence of capacity sufficiency.</summary>
public static class EawGeneratorDispatch
{
    /// <summary>Validate the physical priority roster before dispatch. One control
    /// position per connected machine. Do not silently drop an installed backup.</summary>
    public static void RequireMachineRoster(IEnumerable<string> installed,IEnumerable<string> priority)
    {
        var ids=installed.ToArray();
        var ordered=priority.ToArray();
        ValidateIds(ids);
        ValidateIds(ordered);
        Need(ids.ToHashSet(StringComparer.Ordinal).SetEquals(ordered),"controller and physical roster differ");
    }

    /// <summary>One service at one operating interval, all amounts in kWh.
    /// No time multiplication of energy that has already been integrated.</summary>
    public readonly record struct ServiceBalance(double DemandKwh,double DeliveredKwh,double UnservedKwh)
    {
        public void Verify(double tolerance)
        {
            Need(N(DemandKwh)&&N(DeliveredKwh)&&N(UnservedKwh)&&N(tolerance)&&
                Math.Abs(DemandKwh-DeliveredKwh-UnservedKwh)<=tolerance,"required, delivered and unserved energy do not close");
        }
    }

    public sealed record Capacity(string GeneratorId,double AvailableEnergy);
    public sealed record Share(string GeneratorId,double Fraction);
    public sealed record Delivery(string GeneratorId,double Energy);
    public sealed record Allocation(double RequiredEnergy,IReadOnlyList<Delivery> Deliveries,double UnservedEnergy)
    {
        public double DeliveredTo(string generatorId)=>Deliveries.Single(d=>d.GeneratorId==generatorId).Energy;
    }

    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static void Need(bool condition,string detail)
    {if(!condition)throw new InvalidOperationException("Generator dispatch: "+detail);}
    private static void ValidateIds(IEnumerable<string> ids)
    {
        var roster=ids.ToArray();
        Need(roster.Length>0&&roster.All(x=>!string.IsNullOrWhiteSpace(x))&&
            roster.Distinct(StringComparer.Ordinal).Count()==roster.Length,"distinct physical generator identities required");
    }

    /// <summary>Use the supplied priority order. A zero capacity is explicit;
    /// missing capacity is not replaced by a default. Unserved energy is retained.
    /// Independent units may share an interval, but their capacities must not
    /// contain duplicated physical machine availability.</summary>
    public static Allocation AllocatePriority(double demand,IEnumerable<Capacity> eligibleInPriorityOrder)
    {
        ArgumentNullException.ThrowIfNull(eligibleInPriorityOrder);
        var units=eligibleInPriorityOrder.ToArray();
        ValidateIds(units.Select(u=>u.GeneratorId));
        Need(N(demand)&&units.All(u=>N(u.AvailableEnergy)),"invalid required or available energy");
        var left=demand;var rows=new List<Delivery>(units.Length);
        foreach(var unit in units)
        {
            var delivery=Math.Min(left,unit.AvailableEnergy);
            rows.Add(new(unit.GeneratorId,delivery));
            left=Math.Max(0,left-delivery);
        }
        RequireBalance(demand,left,1e-8,rows.Select(r=>r.Energy));
        return new(demand,rows.AsReadOnly(),left);
    }

    /// <summary>Use shares established independently by the applicable method.
    /// Do not clip allocations to nameplate, redistribute shortfall, or certify
    /// an operating calendar. For H5058 Eq20 the normative layer supplies the
    /// exact nominal-capacity fractions and retains all source diagnostics.</summary>
    public static Allocation AllocateProportional(double demand,IEnumerable<Share> declaredShares)
    {
        ArgumentNullException.ThrowIfNull(declaredShares);
        var units=declaredShares.ToArray();
        ValidateIds(units.Select(u=>u.GeneratorId));
        Need(N(demand)&&units.All(u=>N(u.Fraction)&&u.Fraction<=1)&&
            Math.Abs(units.Sum(u=>u.Fraction)-1)<=1e-12,"complete nonnegative share roster required");
        var rows=units.Select(u=>new Delivery(u.GeneratorId,demand*u.Fraction)).ToArray();
        RequireBalance(demand,0,1e-8+1e-12*demand,rows.Select(r=>r.Energy));
        return new(demand,Array.AsReadOnly(rows),0);
    }

    /// <summary>Exact threshold ownership is an explicit physical/control
    /// choice. A parallel degree-day method may assign equality to primary;
    /// alternative operation may declare either owner, never both.</summary>
    public static bool SecondaryOwnsTemperature(double temperature,double threshold,bool secondaryAtEquality)
    {
        Need(double.IsFinite(temperature)&&double.IsFinite(threshold),"finite temperature boundary required");
        return temperature<threshold||(temperature==threshold&&secondaryAtEquality);
    }

    /// <summary>One calendar per physical machine, including all services and
    /// any declared standby. Caller supplies its existing numerical tolerance.
    /// This does not construct an hourly schedule from monthly heat.</summary>
    public static void RequireCalendar(double calendarHours,double tolerance,params double[] occupiedHours)
    {
        Need(N(calendarHours)&&N(tolerance)&&occupiedHours.All(N)&&
            occupiedHours.Sum()<=calendarHours+tolerance,"shared operating calendar exceeded");
    }

    public static void RequireBalance(double required,double unserved,double tolerance,IEnumerable<double> deliveries)
    {
        ArgumentNullException.ThrowIfNull(deliveries);
        var rows=deliveries.ToArray();
        Need(rows.All(N),"invalid device delivery");
        new ServiceBalance(required,rows.Sum(),unserved).Verify(tolerance);
    }
}
