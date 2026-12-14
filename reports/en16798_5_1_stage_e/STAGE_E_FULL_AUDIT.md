# EPB Rhino — EN 16798-5-1 Stage E (partial native integration)

**Release status: IMPLEMENTATION VALIDATED FOR SELECTED OPERATORS; PRODUCTION H5057/H5050 CLOSURE = HOLD.**

Baseline: `EPB_Rhino_EN16798_7_STAGE_D_FULL_NUMERICAL_VALIDATION_SOURCE.zip`.
External evidence: `standard_package_v0.30_authoritative_validation_and_release_readiness.zip`, companion workbook `Demo_EN_16798-5-1_2026-05-12.xlsm`, v0.31 workbook evidence supplement.

## Implemented and tested

The `En16798Part51NativeHourlyAhuEnergy` C# kernel provides physically source-bound, audit-only EN 16798-5-1 operations:

| Relation | Code | Domain | Python–C# oracle status |
|---|---|---|---|
| 6.4.3.3.1 (72) | FanElectricKwh | AHU mechanical supply/extract, Pa, actual efficiency | 24/24 |
| 6.4.3.3.1 (73) | FanEfficiency | Independent manufacturer characteristic factor | 24/24 |
| 6.4.3.3.2 (76) | GroundExchangeKwh | Explicit outside fraction, air states | 24/24 |
| 6.4.3.3.3 (78) | HeatingWithoutRecoveryKwh | Required heat without recovery | 24/24 |
| 6.4.3.3.4 (79) | RecirculationKwh | Signed thermal energy, non-additive | 24/24 |
| 6.4.3.3.5 (80) | CoolingCoilKwh | Sensible and latent removal, explicitly sourced temperatures and humidity | 24/24 |
| 6.4.3.3.6 (83) | HumidificationWaterKg | Explicit source humidity-ratio states | 24/24 |
| 6.4.3.3.7 (84) | HeatingCoilKwh | Source temperatures and humidification temperature contribution | 24/24 |
| 6.4.3.3.10.1 (87) | AuxiliaryKwh | Three independently sourced non-fan auxiliary terms | 24/24 |

All nine relations are source-audited Python v0.30 operators; **216/216 independent generated vectors pass** at `1e-11*max(1,abs(reference))`. Further Stage E and annual tests: **27 additional checks; combined 243/243 PASS**. These checks are numerical parity for selected relations, *not* complete normative certification.

New owner interfaces:
- `En16798Part51NativeHourlyAhuEnergy.HourInput`, `HourReceipt`, `YearAudit`.
- `EawModel.NativeEn16798Part51AhuHourlyByZoneId` (transient explicit data, absent by default).
- Standard `StageCCalculateRuntime.Execute` reads **already executed** EN 16798-7 physical `PhysicalAirflowByZoneId`, audits the AHU hour, and appends a warning without posting new H5050 energy.
- `ReconcileNationalFanMonths` checks explicitly sourced per-AHU/month device IDs and H5057/H5050 numerical identity without creating competing national final-energy rows.

## Confirmed correctness properties

- Fan volume is taken **only** from EN 16798-7 mechanically identified actual paths; outdoor infiltration, free window ventilation and other uncontrolled flows are excluded.
- The AHU supply temperature must agree with the *executed* ISO 52016 equivalent mechanical supply boundary. Equipment inputs cannot silently overwrite that boundary.
- Positive finite air density/cp/fan efficiencies and source-linked identity required; no default curves or national coefficients invented.
- Both 8760 and 8784-hour SITE/REFERENCE synthetic source scenarios checked, including missing-hour, cross-climate, source identity and multi-zone double-count rejection.
- H5057 and H5050 physical device/month equality can be checked if **independently verified exact source receipts** are supplied; national kWh remain unchanged.
- The existing original Stage C and Stage D tests continue to pass, and R15 native shared storage regression remains passing.

## Explicit OPEN/HOLD limitations

1. **Not complete EN 16798-5-1.** Only 9 numbered operators are implemented in native C# here (some combinations are used in HourInput). The rest of v0.30's 174 inventoried numerical relationships, including AHU state determination, branch switching, fan control curves, variable recovery, coil/dehumidifier control, rotary and pump heat recovery auxiliaries, Annex C/D, source conflicts, remain separate work.
2. **Not automatic AHU authoring.** Zone Manager does not yet produce an authoritative full-year `HourInput`/AHU device identity from frozen equipment curves and control sequences; the model property is optional and transient.
3. **Not full humidity coupling.** Wet-bulb, humidity and latent heat are retained for explicit AHU energy equations but ISO 52016 sensible-only physical airflow projection does not yet represent coupled zone moisture storage or full latent exchanges.
4. **Not native H5057/H5050 posting.** No independent native per-device H5057 final-energy source row and verified H5050 component identity automatically exists. Comparison is audit-only; normal Calculate's original national monthly energy remains untouched.
5. **Normative conflicts unadjudicated.** Source-workbook conflict register v0.31 (Table 27 288 vs 293, (23d)/(24d), (29c), and Eq. (77) latent-heat coefficient) remains HOLD. Eq. (77) is intentionally excluded from production posting. Workbook value checks cannot resolve these disagreements.
6. Multizone shared AHUs require a single physical plant model with fan pressure/control and branch links; summing per-zone fan receipts is blocked.
7. Linux/.NET 8 GH stub-build and cold-load pass. This does NOT constitute execution on real Rhino 8 for Windows.

## Tests and validation commands

Use `scripts/RUN_EN16798_5_1_STAGE_E_OFFLINE.sh` in a clean extraction, with .NET 8 on PATH. The independent Python oracle is included as immutable `python_oracle.json`; its generator and complete v0.30 reference ZIP are included separately.

### Acceptance gates

| Gate | Outcome |
|---|---|
| Python–C# audited equations | 216/216 PASS |
| Stage E combined tests | 243/243 PASS |
| EN 16798-7 Stage C annual ISO 52016 | 24/24 PASS |
| EN 16798-7 Stage D source parity | 1520/1520 PASS |
| R15 shared storage | 14/14 PASS |
| Grasshopper strict stub monolith build | 0 errors / 0 warnings |
| Grasshopper strict cold load | 135 components; 2505 source-defined types; 0 external IVANCALC DLL |
| Native Windows/Rhino 8 | NOT RUN |
| Full EN 16798-5-1 / H5057 / H5050 energy ownership | HOLD |

**Next stage:** complete native AHU state/control graph and source-driven multi-zone plant fan/heat recovery; then hourly-to-monthly component reconciliation and atomic H5057/H5050 source replacement, with normative adjudication prior to acceptance.
