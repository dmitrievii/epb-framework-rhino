namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Non-posting qualification receipts. A positive evidence result permits review,
/// never authorizes a statutory certificate or changes the physical ledger.</summary>
public static class H5056NationalAdmissionDiagnostic
{
    public enum EvidenceState { Missing, Verified, Conflict, NotApplicable }
    public sealed record GateReceipt(string Scope, bool EligibleForReview, bool StatutoryPostingAuthorized, string[] Blockers);
    public static GateReceipt Review(string scope, EvidenceState source, EvidenceState fixture,
        EvidenceState numerical, EvidenceState ownership, EvidenceState capacity, EvidenceState integrity,
        EvidenceState integratedExecution)
    {
        if (string.IsNullOrWhiteSpace(scope)) throw new ArgumentException("Explicit scope required");
        var issues = new List<string>();
        void Require(string name, EvidenceState state, bool allowNotApplicable = false)
        {
            if (!Enum.IsDefined(state)) throw new ArgumentException("Unknown evidence state");
            if (state != EvidenceState.Verified && !(allowNotApplicable && state == EvidenceState.NotApplicable))
                issues.Add(name + ":" + state);
        }
        Require("SOURCE", source); Require("FIXTURE", fixture); Require("NUMERICAL", numerical);
        Require("OWNERSHIP", ownership); Require("CAPACITY", capacity, true);
        Require("ORACLE_INTEGRITY", integrity); Require("INTEGRATED_EXECUTION", integratedExecution);
        return new(scope, issues.Count == 0, false, issues.ToArray());
    }

    /// <summary>Table 45, separate direct electric storage. Table 12-17, Eq35/36 and Eq54.
    /// Negative-control components remain explicit. This operator does not modify a stored result.</summary>
    public sealed record ElectricStorageReceipt(double FloorAreaM2, double VolumeL, double StandbyKWh,
        double BaseConnectionKWh, double CartridgeConnectionKWh, double StorageKWh, double RequiredDhwKWh,
        double ElectricInputKWh, double WithoutCartridgeKWh, double WithoutConnectionsKWh,
        double WithoutEq54KWh);
    public static ElectricStorageReceipt ElectricStorage(double bf, int days, double indoor, double useful,
        double emission, double distribution)
    {
        if (!new[]{bf,indoor,useful,emission,distribution}.All(double.IsFinite) || bf<=0 || days<1 || days>31 || indoor>=65 || useful<0 || emission<0 || distribution<0)
            throw new ArgumentException("Invalid Table 45 storage boundary");
        double volume = Math.Max(150,1.5*bf);
        double delta=65-indoor;
        double standby=(.29+.019*Math.Pow(volume,.8))*delta/45*days;
        double baseLoss=.48*delta*24*days/1000;
        double cartridge=.06*delta*24*days/1000;
        double storage=standby+baseLoss+cartridge;
        double req=useful+emission+distribution+storage;
        return new(bf,volume,standby,baseLoss,cartridge,storage,req,1.005*req,
            1.005*(req-cartridge),1.005*(req-baseLoss-cartridge),req);
    }

    /// <summary>Eq230/229 with explicit DHW nominal power. A heating design rating is not
    /// a substitute for a missing DHW rating. No expected value enters the operator.</summary>
    public sealed record ExchangerReceipt(double DhwPowerKW, double RuntimeHours, double ElectricityKWh,
        double RecoveryKWh, double SecondaryLossReductionKWh, double NetHebIncrementKWh);
    public static ExchangerReceipt SecondaryExchanger(double bf,double usefulDhw,double dhwNominalPower)
    {
        if (!new[]{bf,usefulDhw,dhwNominalPower}.All(double.IsFinite)||bf<=0||usefulDhw<0||dhwNominalPower<=0)
            throw new ArgumentException("Missing or invalid explicit DHW nominal power");
        double hours=2.5*usefulDhw/dhwNominalPower;
        double aux=.005*(44+.076*bf)*hours;
        return new(dhwNominalPower,hours,aux,.5*aux,.01*aux,.49*aux);
    }
}
