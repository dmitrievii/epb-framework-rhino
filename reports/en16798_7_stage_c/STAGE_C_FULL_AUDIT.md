# EN 16798-7 Stage C — independent equation validation and actual ISO 52016 sensible coupling

## Scope and verification — 2026-11-01

Baseline: `EPB_Rhino_EN16798_7_STAGE_B_SDK8_QUALIFIED_FULL_SOURCE.zip` with user-provided Python standard package v1.0 and .NET SDK 8.0.423 (SDK not distributed).

**Implemented**
- New `En16798Part7Iso52016Coupling.cs`: full-axis source validation (including ISO 52016 initialization hours), per-hour EN 16798-7 Method 1 pressure/mass-balance solving, previous-hour zone temperature feedback and physically separate incoming outdoor and mechanical mass flows.
- For ISO 52016's single ventilation heat-transfer input, the streams are projected with the *sensible-energy-conserving* heat-transfer sum `H=(m_mech,in+m_uncontrolled,in)*c_p/3600`, `T_eq=(H_mech*T_mech+H_uncontrolled*T_out)/H`. Negative/outgoing mass is accounted for by steady zone mass balance and not counted again as independent heat gains.
- Mechanical supply temperature alone uses the existing Zone Manager heat-recovery/bypass/fixed-supply controller. Envelope infiltration, ventilation openings and open windows use unconditioned outdoor air; no false mechanical heat recovery.
- Actual ISO executor `ExecuteWithTrace` now accepts independently sourced physical EN 16798-7 yearly inputs. It validates complete zone/hour/climate scenario/time axes, executes pressure solving during the ISO 52016 hour loop, and exposes physical airflow receipts. Year/initialization hour normalization is explicit.
- Optional source-backed execution through the standard `StageCCalculateRuntime` and `Stage6F4ThermalFeedbackRuntime` when `EawModel.NativeEn16798Part7PhysicalAirflowByZoneId` is populated. No physical source => previous legacy route unchanged. Competing EN 16798-1 REQUIRED flow is not added to the ACTUAL flow.
- No fan electricity, H5057 or H5050 energy postings are created by the EN 16798-7 air exchange interface.

**Actual tests**

| Gate | Result |
|---|---|
| Stage C C# tests with real ISO 52016 8760-hour solve, including 744 initialization hours, sign and source HOLD cases | 24/24 PASS |
| Independent Python -> C# sampled comparison | 140/140 PASS, covering 14 equation IDs (10 independently generated samples per ID) |
| Historical Stage B assertions | 17567 base + 17560 Method 1 + 59 extra + 2 interfaces PASS |
| Stage 7.2R15 shared-generator-storage regression | 14/14 PASS |
| Grasshopper .NET 8 stub monolithic build | 0 errors, 0 warnings |
| Grasshopper cold-load, source identity census | PASS: 135 components, 2499 source-defined types, 0 external IVANCALC references |
| Clean extracted ZIP: 140/140 Python–C# oracle cases | PASS |
| Clean extracted ZIP: 24/24 real annual ISO coupling | PASS |
| Clean extracted ZIP: R15 14/14 regression | PASS |
| Clean extracted ZIP: monolithic build and cold-load | PASS: 0 warnings / 0 errors, 135 GH components, 2499 source-defined types, 0 external IVANCALC DLL |
| Genuine Windows/Rhino 8 validation | NOT RUN |

In the independent 2025 fixture, the physical airflow scenario changed annual ISO 52016 heating from **8181.596 kWh to 11712.212 kWh**. These values are for a fixture, not an indication of real building performance. SITE/REFERENCE mixing, weather-axis mismatch and missing hours fail closed. 8784-source completion is checked but full real leap-year ISO rerun in Stage C tests is not performed.

**Remaining normative and product boundaries**

1. **76 of 77** equation inventory entries have C# operator mappings and compile, but **only 14 unique equation IDs have independent Python/C# numerical parity samples** in this release. The remaining mapped entries are not independently qualified; the last Table 11 altitude-density entry is a documented external-source blocker, no invented 288/293 denominator.
2. Source paths/windows and mechanical mass series must be provided on the prepared-hour weather axis. Automatic physical path geometry, opening schedules, wind Cp/terrain/height and controls directly from Zone Manager are NOT authored in the normal UI. The `EawModel` field is a strictly optional transient production handoff, not a claim that all default projects execute EN 16798-7.
3. The pressure solver is selected single-zone Method 1 with declared previous-hour thermal lag; full simultaneous multizone pressure network, natural ducts across nodes, hybrid controllers, predictive window ventilation, latent enthalpy/humidity and actual ventilation fan electricity remain unclosed.
4. EN 16798-5-1 / ÖNORM H5057 system electricity and H5050 final-energy posting remain HOLD. The current result is an actual hourly **sensible thermal coupling**, not full ventilation-system or building-energy certification.
5. All builds are Linux with Grasshopper API stubs; Windows/Rhino 8 native runtime is untested.

**Reproduce**

```sh
# From repository root, with .NET 8 SDK installed:
dotnet run -c Release --project tests/IVANCALC.Eaw.En16798Part7.StageC.Oracle.Tests
dotnet run -c Release --project tests/IVANCALC.Eaw.En16798Part7.StageC.Coupling.Tests
dotnet run -c Release --project tests/IVANCALC.Eaw.En16798Part7.StageA.Tests
dotnet build -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj
dotnet run -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests -- --cold-load
```

No .NET SDK binaries or proprietary fonts are included in the Source ZIP.
