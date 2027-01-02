using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Canonical monthly state ordering and identity. Calculation state is not a
/// technology identifier. RK sizing is one state, not a second result in an SK run.</summary>
internal static class H5050MonthlyStateSchedule
{
    internal static ClimateBasis Other(ClimateBasis basis) => basis switch
    {
        ClimateBasis.Reference => ClimateBasis.Site,
        ClimateBasis.Site => ClimateBasis.Reference,
        _ => throw new ArgumentOutOfRangeException(nameof(basis))
    };

    internal static H5050ScenarioKind Identity(EawReferenceCompatibleState state, ClimateBasis basis) => (state,basis) switch
    {
        (EawReferenceCompatibleState.Actual,ClimateBasis.Reference) => H5050ScenarioKind.RealReferenceClimate,
        (EawReferenceCompatibleState.Actual,ClimateBasis.Site) => H5050ScenarioKind.RealSiteClimate,
        (EawReferenceCompatibleState.ReferenceVentilation,ClimateBasis.Reference) => H5050ScenarioKind.ReferenceVentilationReferenceClimate,
        (EawReferenceCompatibleState.ReferenceVentilation,ClimateBasis.Site) => H5050ScenarioKind.ReferenceVentilationSiteClimate,
        (EawReferenceCompatibleState.Allowable,ClimateBasis.Reference) => H5050ScenarioKind.AllowableReferenceClimate,
        (EawReferenceCompatibleState.Allowable,ClimateBasis.Site) => H5050ScenarioKind.AllowableSiteClimate,
        _ => throw new ArgumentOutOfRangeException(nameof(state), "Invalid monthly state/climate combination.")
    };

    internal static ClimateBasis ClimateOf(H5050ScenarioKind kind) => kind switch
    {
        H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.AllowableReferenceClimate=>ClimateBasis.Reference,
        H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate or H5050ScenarioKind.AllowableSiteClimate=>ClimateBasis.Site,
        _=>throw new InvalidOperationException("Unknown monthly state identity.")
    };

    // The complete set of independently prepared inputs is checked before work
    // starts. A failed materialization is an explicit hold, never a zero input.
    internal static void ValidatePreparedRoster(IEnumerable<(H5050ScenarioKind Kind,ClimateBasis? Climate,bool HasFailure)> roster)
    {
        var rows=roster.ToArray();
        if(rows.Length==0||rows.Select(r=>r.Kind).Distinct().Count()!=rows.Length)
            throw new InvalidOperationException("Monthly state plan requires distinct state identities.");
        foreach(var row in rows)
        {
            var climate=ClimateOf(row.Kind);
            if(row.Climate.HasValue==row.HasFailure||row.Climate is {} declared&&declared!=climate)
                throw new InvalidOperationException("Monthly state input is missing, conflicting or belongs to a different climate.");
        }
    }

    // An auxiliary independent thermal basis is not a second final energy
    // state. Check uniqueness by scenario AND purpose, not by scenario alone.
    internal static void ValidatePreparedWorkRoster(IEnumerable<(H5050ScenarioKind Kind,ClimateBasis? Climate,bool HasFailure,bool IndependentBasis)> roster)
    {
        var rows=roster.ToArray();
        if(rows.Length==0)throw new InvalidOperationException("Empty monthly work roster.");
        foreach(var purpose in rows.GroupBy(r=>r.IndependentBasis))
            ValidatePreparedRoster(purpose.Select(r=>(r.Kind,r.Climate,r.HasFailure)));
        if(rows.Any(r=>r.IndependentBasis&&r.Kind is not (H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)))
            throw new InvalidOperationException("Independent heating basis requires an allowable state identity.");
    }

    internal static void VerifyPreparedSource(H5050ScenarioKind kind,EawCalculationRequest source,
        EawCalculationRequest? returnedSource,ClimateBasis returnedRequestClimate,ClimateBasis? calculatedClimate,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var climate=ClimateOf(kind);
        if(!ReferenceEquals(source,returnedSource)||source.ClimateBasis!=climate||returnedRequestClimate!=climate||
            calculatedClimate is {} calculated&&calculated!=climate)
            throw new InvalidOperationException("Monthly state execution changed its physical input or climate identity.");
    }

    // Authenticate the state identity of the prepared equipment receipt at
    // the common executor boundary, before admitting any subsequent work.
    internal static void RequireReferenceCompatibleReceipt(H5050ScenarioKind expected,EawReferenceCompatibleResult receipt,CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        Batch.Verify(expected,Identity(receipt.State,receipt.ClimateBasis),token);
        if(receipt.ComparativeH5050 is {} energy)
            Batch.Verify(expected,energy.Scenario,token);
    }

    internal static IReadOnlyList<ClimateBasis> Climates(ClimateBasis first=ClimateBasis.Reference) =>
        Array.AsReadOnly(new[]{first,Other(first)});

    // Only installed Actual and reference-ventilation states are scheduled here.
    // Allowable plants must be independently materialized and sized first.
    internal static H5050ScenarioKind InstalledIdentity(ClimateBasis climate,bool referenceVentilation)
        =>Identity(referenceVentilation?EawReferenceCompatibleState.ReferenceVentilation:EawReferenceCompatibleState.Actual,climate);

    internal static IReadOnlyList<(ClimateBasis Climate,bool ReferenceVentilation,H5050ScenarioKind Scenario)> InstalledStates(bool includeReference)
        =>Array.AsReadOnly((from climate in Climates()
            from reference in includeReference?new[]{false,true}:new[]{false}
            select (climate,reference,InstalledIdentity(climate,reference))).ToArray());

    /// <summary>Materialize the installed physical source for the requested climate
    /// and reference-ventilation boundary, without inventing an allowable plant.
    /// Reference-ventilation uses the installed equipment only where the existing
    /// normative comparison explicitly requires it. Zul needs its own materializer.</summary>
    internal static EawCalculationRequest MaterializeInstalled(EawCalculationRequest source,H5050ScenarioKind kind)
    {
        ArgumentNullException.ThrowIfNull(source);
        var (climate,reference)=InstalledBoundary(kind);
        return source with{ClimateBasis=climate,ComparisonReferenceVentilation=reference};
    }

    // The historical air convention has its own explicit thermal reference flag.
    // It uses the same installed scenario identity but never changes the
    // unrelated H5056 comparison-method flag or claims a Zul equipment state.
    internal static EawCalculationRequest MaterializeInstalledAir(EawCalculationRequest source,H5050ScenarioKind kind)
    {
        ArgumentNullException.ThrowIfNull(source);
        var (climate,reference)=InstalledBoundary(kind);
        return source with {ClimateBasis=climate,ApNaturalReferenceVentilation=reference,
            EnableApEquivalentH5050Settlement=false,ComparativeReferencePlant=null,ComparativeAllowablePlant=null};
    }

    private static (ClimateBasis Climate,bool ReferenceVentilation) InstalledBoundary(H5050ScenarioKind kind)
    {
        var climate=ClimateOf(kind);
        if(kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)
            throw new InvalidOperationException("Independent allowable plant cannot be materialized from installed state.");
        return (climate,kind is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate);
    }

    /// <summary>One calculation transaction owns each independent state. An
    /// attempted state cannot be retried through a different settlement path.
    /// A hold remains a hold; no substitute or zero ledger is manufactured.</summary>
    internal sealed class Batch
    {
        private readonly HashSet<H5050ScenarioKind> attempted = new();
        internal void Claim(H5050ScenarioKind kind,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(!Enum.IsDefined(kind) || !attempted.Add(kind))
                throw new InvalidOperationException("REF16A HF1: invalid or duplicate monthly state execution.");
        }
        internal static void Verify(H5050ScenarioKind kind,H5050ScenarioKind actual,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(actual!=kind)
                throw new InvalidOperationException("REF16A HF1: monthly state identity changed during execution.");
        }
        internal T Evaluate<T>(H5050ScenarioKind kind, CancellationToken token,
            Func<T> operation, Func<T,H5050ScenarioKind> identify)
        {
            token.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(operation);
            ArgumentNullException.ThrowIfNull(identify);
            Claim(kind,token);
            var result=operation();
            token.ThrowIfCancellationRequested();
            Verify(kind,identify(result),token);
            return result;
        }

    }

    internal static IReadOnlyList<T> EvaluatePair<T>(ClimateBasis first, CancellationToken token, Func<ClimateBasis,T> calculate)
    {
        ArgumentNullException.ThrowIfNull(calculate);
        var climates=Climates(first);
        var results=new T[climates.Count];
        for(int i=0;i<climates.Count;i++)
        {
            token.ThrowIfCancellationRequested();
            results[i]=calculate(climates[i]);
        }
        token.ThrowIfCancellationRequested();
        return Array.AsReadOnly(results);
    }
}
