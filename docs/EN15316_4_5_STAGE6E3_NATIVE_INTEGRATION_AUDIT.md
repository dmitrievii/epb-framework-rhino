# Stage 6E.3 — District Energy → H5056/H5050 Native Integration & Ownership Closure

Date: 2026-10-31
Baseline: `IVANCALC_Eaw_EPB_EN15316_4_5_STAGE6E2R1_PYTHON_PARITY_FULL_SOURCE.zip`
Baseline SHA-256: `55663d1b43dcb4b8ca92b20441917de157d84df2decb048ce46d230138872da4`

## Delivered contract (opt-in, source-closed, no fallback)

- `EawBuildingSystems.FrozenDistrictEnergyNetworks`: optional immutable EN15316-4-5 supplier/network/meter configuration originating from Zone Manager; no late static resolution in Calculate.
- `EawModel.Stage6E3NativeDistrictEnergyCandidates`: ephemeral, independent per-climate monthly energy and indicator receipts; no auto-generated supplier data.
- `EawCalculationRequest.NativeDistrictEnergyCandidates`: typed GH → AT orchestration transmission; source candidates must reference an identical physical frozen Zone Manager contract instance.
- `H5050NativeDistrictEnergyCoupling`: strict atomic validation before any ledger modification.
- `H5050EnergyCarrierLedger.DistrictEnergyBoundaryEvidence`: separately retained, **non-additive** monthly external supplier PEF, CO2, RER, WHR and CHR.
- `EawScenarioResultData.DistrictEnergyBoundaryEvidence`: supplier evidence available for downstream display/export. `DistrictMeterDelivery` in Eaw metrics reports physical kWh; other network ratios remain in typed evidence (not placed in summable metrics where an invalid annual summation would be displayed).

## Physical ownership and source closure

1. Every supplier receipt is matched to system ID, physical external network ID, supplier, building delivery meter and frozen system set.
2. Site and reference climates require independent twelve-month arrays and the same frozen physical network and zone; allowable/reference-ventilation scenarios remain untouched.
3. Source time-step must be monthly. Month keys must be unique, ordered January–December `yyyy-MM`, present in each meter/design receipt, and have one accounting year.
4. Each month: meter energy equals EN15316-4-5 computed indicator input, and the computed generation-side output is finite and at least as large as delivery. External losses stay **outside** the building.
5. H5056 final balance must be independently source closed and correspond to an exclusive district-heated zone; heating + DHW final delivered energy must equal the 12 building meter receipts.
6. The already-existing H5050 district heat carrier rows must exactly agree with H5056 service rows. Their monthly kWh and all auxiliary electricity are preserved. No new final energy, generator fuel, external network losses, network pumping electricity, CHP electricity exports, or supplier primary energy is posted to H5050.
7. A nationally authorized district-heating carrier selection, explicitly linked to the **same** frozen national choice sheet, may reclassify the existing H5050 carrier row among the three available OIB categories (renewable, nonrenewable, CHP). It does not use RER/WHR/CHR as implicit legal classification and does not replace OIB national conversion factors with EN15316-4-5 supplier indicators.
8. A second posting on the same ledger, duplicate supplier owner, duplicate H5050 service row, missing output identity, non-finite values and on-site generator collision are hard failures.

## Implementation scope and remaining blockers

**Implemented**: opt-in native heating source reconciliation and national H5050 carrier reclassification with exclusive H5056/H5050 source checks; frozen-GH → orchestration → result evidence transit; two-scenario validation. The existing H5056 energy ledger is not silently replaced, because its building-end-use energy is already authoritative.

**HOLD — district cooling:** H5050 does not currently expose an independently sourced district-cooling carrier/conversion factor, and H5058 does not provide a source-owned district-cooling handoff on this path. A cooling supply receipt explicitly raises `EN45-6E3-COOLING_CARRIER_HOLD` instead of mapping to grid electricity or any district-heat class.

**HOLD — user-facing authoring and automatic receipt generation:** the Zone Manager graphical editor does not yet expose the new supplier ID, metering, factor-provenance, national class or twelve monthly source inputs. The authoring data model and typed Calculate route exist, but no default record is fabricated; until a separately validated producer fills the two candidates the pre-existing results remain unchanged. This prevents claiming end-to-end automatic commissioning of district energy.

**HOLD — national legal factor policy:** EN 15316-4-5 system-specific `fPnren/fPren/fPtot/fCO2` are separately reportable; they are not automatically valid H5050/OIB national factors. A national choice sheet and category source are required for each carrier. Published OIB catalogue factors remain in force.

**HOLD — shared/multi-zone:** because generic H5050 thermal carrier rows do not retain unambiguous per-zone external meter lineage, multiple district-heated zones / meters within one consolidated national ledger are not accepted. Requires full zone-specific native row ownership before relaxation.

**HOLD — compiled native Rhino:** Linux Grasshopper API-stub compile does not replace actual Rhino 8 cold-load and UI test.

**HOLD — full legacy test solution:** pre-existing CS0433 duplicate types between monolithic Grasshopper and Normative.At2025 block the old Stage6D3 test project. New functionality is separately compiled and tested.

**Unchanged:** EN15316-4-5 Stage6E2R1 numerics; EN15316-5 single physical tank contracts; on-site CHP/HP/boiler native posting; H5050 national catalogue coefficients; independent PV owner and on-site electricity. No additional executable normative-literal branch.

## Executed tests

| Command or test | Result |
|---|---|
| Stage6E3 native integration test | 87/87 PASS |
| Stage6E2R1 numerical + Python reference parity regressions | 276/276 PASS |
| Stage6E1 frozen contract regression | 46/46 PASS |
| Stage6C9 shared physical plant | 31/31 PASS |
| Orchestration .NET 8 Release compile | 0 errors, 0 warnings |
| Grasshopper API-stub .NET 8 Release compile | 0 errors, 0 warnings |
| Stage6D3 old coupling test | BLOCKED: duplicate CS0433 types, pre-existing monolith/test project conflict |
| Native Rhino 8 cold-load | NOT RUN |

**Accuracy note:** These counts demonstrate source-level and unit/test fixture closure; they do not amount to normative certification, nationwide supplier classification validation or a live Rhino demonstration. EN 15316-4-5:2017 original-formula visual audit remains an open source requirement inherited from Stage6E2R1.

## Verification commands

```bash
DOTNET_CLI_HOME=/tmp/dotnethome dotnet run --project tests/IVANCALC.Eaw.EN15316Part45Stage6E3.NativeCoupling.Tests -c Release --ignore-failed-sources
DOTNET_CLI_HOME=/tmp/dotnethome dotnet run --project tests/IVANCALC.Epb.EN15316Part45Stage6E2.Tests -c Release --ignore-failed-sources
DOTNET_CLI_HOME=/tmp/dotnethome dotnet run --project tests/IVANCALC.Epb.EN15316Part45Stage6E1.Tests -c Release --ignore-failed-sources
DOTNET_CLI_HOME=/tmp/dotnethome dotnet build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -p:UseGrasshopperStubs=true -c Release --ignore-failed-sources
```
