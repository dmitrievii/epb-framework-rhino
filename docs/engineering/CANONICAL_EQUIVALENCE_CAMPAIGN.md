# Canonical monthly production — consolidated equivalence campaign

Approved scope: recover historical operators and conventions, generalize the physical model, establish one production execution path, qualify full numerical equivalence. Continue Master PR #10; no new solver generation or symptom-specific phases.

## Evidence boundary at 57cd076
- 44 historical configurations, 88 exact receipt comparisons, 528 both-path records, 264 report states. Historical route census is NOT_ESTABLISHED_BY_HISTORICAL_REPLAY; archived alpha.45 records 0 statutory-source-closed states and 0 native original cases.
- Latest inspected CI 49530984837: four worker suites pass, Master source admission remains blocked by 11 findings. HP storage/auxiliary blockers have cleared. M01 is a synthetic mixed-system test, not the historical 44-case admission.
- Locked historical fixtures and tolerances stay unchanged. Current comparative receipts are witnesses, not canonical production acceptance.

## Recovery and first-divergence matrix (open until executable equivalence is established)

| Domain | Existing operator/evidence to recover | Canonical boundary | First divergence to trace | Acceptance |
|---|---|---|---|---|
| B8110 | B8110MonthlyDemandCalculator; frozen conventional/local/NWG receipts | physical zone and independent scenario | envelope, profile, gains, monthly useful loads | same monthly vectors; correct scenario binding |
| H5056 | H5056HeatPumpGenerationCalculator; H5050MaximumReferenceDiagnostic; H5056SharedReferenceEquipment | common physical owner, independently materialized reference plant | Eq103 design vs interval calendar, service allocation, climate and sink/source classes | rating authority and monthly energy/operating-time parity; no engineering capacity promotion |
| H5056 | H5056HeatingPeriodCalculator; H5056H5057PeriodCoupling; Eq74 upstream receipts | common operating calendar | 0.071863 kWh/a heating outside calendar | explicit normative allocation and conserved energy |
| H5057 | H5057EquationKernel; H5057HistoricalValidationRecovery; retained characteristic receipts | independent reference AHU state | two unsupported Eq82–84 active characteristic evaluations | source-supported rows/conditions and monthly treatment parity |
| H5058 | H5058CoolingCalculator; H5058SharedRltBinding | owner-wise cooling inlet, capacity and periods | reference air inputs then 924.264905 kWh/a active-period unserved load | source-supported inlet, correct equipment and cooling coverage |
| H5059 | H5059 lighting benchmark and actual input rules | scenario service ledger | profile, floor area, operating days, lighting gains | monthly lighting and coupled thermal parity |
| H5050/OIB | H5050ReferenceEquipmentPlanner; H5050ReferenceRequirementBoundary; H5050NwgAnnualRequirementAdmission | independent reference equipment, annual requirement and six-state publication | REFERENCE_EQUIPMENT_MISSING for two Zul climates; NormativeLimitAvailable always false; annual finding currently unconditional | genuine evidence-gated admission, independent plant receipts and requirement parity, not boolean overrides |

The matrix is a starting inventory, not a completed mapping. Each operator must receive exact source entry points, applicable historical fixture IDs, equation and applicability provenance, input and intermediate vectors, and equivalence evidence. Recover qualified ambiguous conventions before seeking new external comparisons; new physical combinations must have their own proof.

## Execution

Run `python build/dev_validate.py --quick` for the monthly campaign and all five independent integration suites; `--full` includes the retained hourly suite. A local shell-capable agent can iterate without pushing. The managed validator now reports independent attempt PASS/FAIL/BLOCKED rows and still returns nonzero on any failure. A fresh successful managed-build marker is required before integration suites run even if a later regression fails. Integrity or compilation failures remain hard prerequisites. Historical monthly groups run independently, and the historical comparison still executes after group failures to report missing or divergent receipts; the strict oracle is unchanged. Historical discrepancy matrix JSON must be parseable. Do not poll CI.

## Release gate

1. Preserve exact historical oracle and all numerical tolerances. No changed fixtures or relaxed guards.
2. Materialize all 44 configurations as ordinary editable physical models and independently execute Actual/Reference/Zul × RK/SK through one canonical route; compare monthly intermediates to historical witnesses and applicable normative targets (0.01 kWh/(m²·a)).
3. Prove unique equipment ownership, complete service settlement, reference plan selection, calendar and parameter sensitivity, negative controls and M01–M04 mixed/shared equipment coverage. A passed M01 is necessary but not sufficient.
4. Retire active alternative calculation paths only after equivalence proof; preserve historical sources for provenance and migration.
5. Full managed qualification, then native Rhino build, document roundtrip, UI authoring and numerical parity. One cumulative package after acceptance.

This commit is qualification infrastructure and a recovery inventory; it does not assert numerical closure, historical operator migration, or native admission.
