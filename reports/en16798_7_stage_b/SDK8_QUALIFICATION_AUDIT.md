# EN 16798-7 Stage B — SDK 8 C# execution qualification

## Actual execution in this revision

SDK: .NET 8.0.423, Linux x64, SDK archive supplied by user. SDK is **not** distributed with the project. All results below came from actual executed C# programs, not static analysis.

| Gate | Result |
|---|---|
| EN16798-7 Stage B C# test runner | PASS: source tests 17,567 assertions; expanded Method 1 17,560 assertions; additional equations 59 assertions; verification interfaces 2 assertions |
| Stage 7.2R15 native shared storage regression | PASS: 14/14 |
| Grasshopper monolithic .NET 8 stub build | PASS: 0 warnings, 0 errors |
| Monolithic Grasshopper cold-load with strict new roster | PASS: 135 concrete components, 2,497 source-defined types, no external IVANCALC assembly references |
| Full on-device Windows/Rhino 8 GHA execution | NOT RUN |
| Full 76/76 independent Python–C# equation-by-equation parity | NOT PROVEN |
| Complete EN16798-7 multi-zone, duct and Method 2 normative workflows | NOT PROVEN |
| Native ISO 52016 and H5057/H5050 productive airflow/auxiliary coupling | HOLD |

## Corrected compiler errors

Initial strict monolithic compilation exposed six nullable-flow analysis errors in legacy Stage R15, **not** EN16798-7 formulas. Fixed by using `DoesNotReturnIf(false)` contract for a physical `Require` precondition, and validating the frozen Zone Manager heating plant/storage with one pattern-bound list and null-conditional access. Calculation equations, energy allocation and immutable component GUIDs were not changed.

## Strict census

The old Stage R14 census remains unmodified. New census `specification/phase7_23/en16798_7_stage_b_sdk8_numeric_qualification_monolithic_snapshot.json` freezes exactly 135 GH component type names and 2,497 source-defined types with their full-name SHA-256 `bb0dc3b32e923701c2dd769435dc05ca1b8ec236c0ea4ba816af940a53e40afe`.

## Coverage policy

The original Stage B `EQUATION_CROSSWALK.csv` was a historical uncompiled source mapping and is retained verbatim. `EQUATION_CROSSWALK_SDK8_QUALIFICATION.csv` records source mappings now compiled in C# but **does not** certify each of the 76 equations as independently validated. The 77th Table 11 altitude-density item remains blocked on source-family conflict (293 vs 288 denominator), with no invented choice.

## Required follow-up

Provide/resolve only new missing data or technical choices explicitly, before their dependent implementation: canonical path/window schedules from Zone Manager; external wind Cp/terrain configuration; multi-zone network and control inputs; independent SITE/REFERENCE boundary conditions; EN16798-5-1 fan/air-handling energy. Keep mechanical supply and infiltration physically separate, especially for heat recovery. Do not treat EN 16798-1 required flows as actual flows.

**Release status:** compiled and numerically exercised C# Stage B source with passing Linux monolithic stub checks; not a production-qualified ISO52016/H5050 integration.
