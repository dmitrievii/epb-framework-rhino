namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056AirTreatmentSemanticState
{
    SourceExactRepair,
    SourceExactScalarEvidenceProductionAllocationBlocked,
    BlockedSourceConflict,
    BlockedSourceGap,
    CrossStandardFailClosed,
}

public sealed record H5056AirTreatmentFinding(
    string FindingId,
    H5056AirTreatmentSemanticState State,
    bool ProductionExecutionAllowed,
    bool SourceSemanticsClosed,
    string Resolution,
    string StableCode);

/// <summary>
/// Machine-readable Phase 5.6 disposition. Printed equations are repaired where their semantics are
/// unambiguous. Conflicted direct/combined Qcorr allocation, central mixed-air/recirculation and the
/// defective automatic frost-duration cross-reference remain explicit blockers rather than guessed
/// production policies.
/// </summary>
public static class H5056AirRltSourceSemantics
{
    public static readonly IReadOnlyList<H5056AirTreatmentFinding> All = new[]
    {
        new H5056AirTreatmentFinding("AUD-H5056-024", H5056AirTreatmentSemanticState.SourceExactRepair, true, true,
            "H 5057 -> H 5056 §11 handoff is materialized before generator sizing and final balance.", "PH56-H5056-AIR-HANDOFF"),
        new H5056AirTreatmentFinding("AUD-H5056-025", H5056AirTreatmentSemanticState.SourceExactRepair, true, true,
            "Generic efficiency-product proxy is removed; Eq.(178)-(184)/(188) pure-indirect route is explicit.", "PH56-H5056-AIR-EQ178-188"),
        new H5056AirTreatmentFinding("AUD-H5056-026", H5056AirTreatmentSemanticState.SourceExactRepair, true, true,
            "H 5057 Eq.(104) is implemented from airflow, operating time, temperature and heat-recovery inputs.", "PH56-H5057-EQ104"),
        new H5056AirTreatmentFinding("AUD-H5056-027", H5056AirTreatmentSemanticState.SourceExactScalarEvidenceProductionAllocationBlocked, false, false,
            "Eq.(190)-(196) scalar frost-preheater calculation is implemented for explicit runtime/bin evidence; final §11 allocation remains blocked while NAQ-H5056-017/018 are open.", H5056AirHeatingCalculator.FrostRuntimeBlockerId),
        new H5056AirTreatmentFinding("AUD-H5056-028", H5056AirTreatmentSemanticState.BlockedSourceConflict, false, false,
            "Direct/combined Eq.(179)/(187)/(188) Qcorr,h allocation is internally conflicting and is not sign-fitted.", H5056AirHeatingCalculator.QcorrConflictBlockerId),
        new H5056AirTreatmentFinding("AUD-H5056-029", H5056AirTreatmentSemanticState.BlockedSourceGap, false, false,
            "Central mixed-air/recirculation route is typed but no outdoor-air formula is reused where the source says it is not calculable.", H5056AirHeatingCalculator.MixedAirBlockerId),
        new H5056AirTreatmentFinding("AUD-H5056-030", H5056AirTreatmentSemanticState.BlockedSourceGap, false, false,
            "Automatic frost duration is not inferred from the defective source cross-reference; uncontrolled runtime or controlled monthly bins must be explicit.", H5056AirHeatingCalculator.FrostRuntimeBlockerId),
        new H5056AirTreatmentFinding("AUD-H5056-039", H5056AirTreatmentSemanticState.SourceExactRepair, true, true,
            "Evaporative Eq.(258)/(260) auxiliary is calculated from topology/runtime even when QSt,RLT is zero.", "PH56-H5056-HUM-EQ258-260"),
        new H5056AirTreatmentFinding("AUD-H5056-040", H5056AirTreatmentSemanticState.SourceExactRepair, true, true,
            "All five Table-62 steam factors and carrier identities are preserved; no global electric 1.16 fallback remains.", "PH56-H5056-HUM-T62"),
        new H5056AirTreatmentFinding("AUD-H5056-041", H5056AirTreatmentSemanticState.SourceExactRepair, true, true,
            "Canonical RLT authoring exposes Table-61/Table-62 humidifier topology and Phase-5.6 numerical routing.", "PH56-H5056-HUM-CONTRACT"),
        new H5056AirTreatmentFinding("AUD-H5057-015", H5056AirTreatmentSemanticState.CrossStandardFailClosed, false, false,
            "Source-open H 5057 results are rejected at every H 5056 RLT/air/humidification boundary.", "EAW-H5057-XSTD-015"),
        new H5056AirTreatmentFinding("PH56-H5056-002", H5056AirTreatmentSemanticState.SourceExactRepair, true, true,
            "Annex-D scaling/aggregation preserves carrier-resolved humidification, air-heating, PV/hydrogen and related init-only fields.", "PH56-H5056-ANNEXD-AGGREGATION"),
    };
}
