# WP-23 R7H6 E4E3D4 — Consolidated cold-climate qualification

**Production HOLD.** Focused .NET 8.0.423 build succeeded, zero warnings/errors. 457 inherited assertions and 8+13+14 targeted physical checks pass. No physical equations or tolerances changed. Two production source files changed: environmental passport and native physical export.

## Native integration and evidence contract

An opt-in PredictiveSurfaces property on the environmental Passport passes explicit local surface contracts into Stage J6 and records their provenance in preflight. Without native humidity transport, predictive surfaces reject. The existing source-bound geometry checks remain in the coupled solver. Old authored legacy surface sources still reject. New native inputs are part of the existing request fingerprint. This is a typed API, not a new Zone Manager editor.

For fixed-roster predictive frost or surface models, a conditional hourly/ventilation.jsonl dataset is included in the accepted evidence fingerprint and ZIP. The reconciler checks chronology, AHU receipt-to-ledger equality, ice mass and enthalpy continuity, device-level defrost electricity, and surface film continuity (from the second receipt). Initial surface inventory is bound to the request; the independent audit checks the first receipt against the declared film. Old export path is unchanged. Full-year native phase-change case exercises frost, defrost and evaporation of seeded film during initialization; no new interior condensation occurs in this native fixture. Native equipment heating shortage is preserved. Native full annual export includes 16 datasets and retains separate national reference/physical reporting; normative scenario completeness is not asserted.

## Qualification environment and provenance

Linux, .NET 8.0.423, 4 GiB cgroup memory ceiling. 48-zone annual calculations use frozen D3 integrated harness and assemblies, since D4 modifies only native input materialization and export, not the direct H6 physics path. Assembly SHA-256 inventory: only Grasshopper and test harness DLL differ. Final-build 168-hour combined case matches all five D3 fingerprints. Native cases use final D4 build. Concurrent annual runs and other qualification activity overlap, timing is observational only. No native Rhino UI/Windows execution.

## Integrated annual qualification

48 zones, 794 thermal nodes, 82 interzone walls, 24 AHUs, heating and cooling terminals, three generation owners, heating buffer, 744 initialization replay plus 8760 reporting hours. Synthetic -5 C winter and 30 C dry/humid summer, no drying shoulder. All AHUs use explicit synthetic frost model (eta=.98, k=.4/kg, threshold=.4 kg, maximum 5 kg, defrost .01 kW). Two predictive local surfaces on Z1, window U=4.5 W/m2K, moisture generation 1.2 kg/h in first six reporting hours, seeded wall film .01 kg. Nonfreezing local surface model only.

Annual return codes: {'annual_ram': 0, 'annual_disk': 0}. Matched complete fingerprints: 5/5; annual pair PASS=True.

### annual_ram

- Accepted 9504 hours, 744 replay, 8760 reporting, zones 48.
- Full resource and physical summary: `{"Charge": 3051.6587699146044, "Coil": 48.56245189522665, "CoilCooling": 85098.32488171385, "Condensate": 36693.95587756566, "Discharge": 2641.5615475228087, "DiskBytes": 0, "LedgerResidual": 4.3853809472693683e-14, "ManagedAfterCollection": 1502196728, "PeakWorkingSetBytes": 1937879040, "PreheatKwh": 0, "RecoveryCondensate": 70.40462630872511, "ReportingCarrier": 92904.22434880324, "ReportingCooling": 21740.65084291034, "ReportingHeating": 185689.42148486435, "Seconds": 496.1599103, "ThermalResidual": 1.2588635911470192e-06, "Water": 11994.102391554796}`
- Frost: `{"DefrostCarrierKwh": 0.3976603452655152, "DefrostElectricKwh": 0.39766034526551536, "DefrostEvents": 41, "DegradedEvents": 57116, "DepositedKg": 8.118773029884917, "FinalIceKg": 3.8550138748552847, "FrostEvents": 33, "MaxAhuEnergyResidualKwh": 1.2663093455766994e-09, "MaxAhuVaporResidualKg": 1.2449805630865285e-09, "MaxIceEnergyResidualKwh": 0, "MaxIceMassResidualKg": 0, "MaxIceSaturationError": 0, "MeltwaterKg": 4.26375915502963, "MinimumDegradedEfficiency": 0.8605823040548797, "PartialEvents": 28}`
- Surface: `{"CondensationKg": 0.08766281753646926, "EvaporationKg": 0.09766281753646927, "FinalFilmKg": {"Z1/EXT-Z1": 0, "Z1/WIN-0": 0}, "MaxFilmErrorKg": 0, "MaxHeatErrorW": 1.7763568394002505e-15, "MaxHumidityResidualKg": 8.881784197001252e-16, "MaxLawErrorKg": 8.634591888712073e-09}`

### annual_disk

- Accepted 9504 hours, 744 replay, 8760 reporting, zones 48.
- Full resource and physical summary: `{"Charge": 3051.6587699146044, "Coil": 48.56245189522665, "CoilCooling": 85098.32488171385, "Condensate": 36693.95587756566, "Discharge": 2641.5615475228087, "DiskBytes": 2807838841, "LedgerResidual": 4.3853809472693683e-14, "ManagedAfterCollection": 134472552, "PeakWorkingSetBytes": 514236416, "PreheatKwh": 0, "RecoveryCondensate": 70.40462630872511, "ReportingCarrier": 92904.22434880324, "ReportingCooling": 21740.65084291034, "ReportingHeating": 185689.42148486435, "Seconds": 568.0305787, "ThermalResidual": 1.2588635911470192e-06, "Water": 11994.102391554796}`
- Frost: `{"DefrostCarrierKwh": 0.3976603452655152, "DefrostElectricKwh": 0.39766034526551536, "DefrostEvents": 41, "DegradedEvents": 57116, "DepositedKg": 8.118773029884917, "FinalIceKg": 3.8550138748552847, "FrostEvents": 33, "MaxAhuEnergyResidualKwh": 1.2663093455766994e-09, "MaxAhuVaporResidualKg": 1.2449805630865285e-09, "MaxIceEnergyResidualKwh": 0, "MaxIceMassResidualKg": 0, "MaxIceSaturationError": 0, "MeltwaterKg": 4.26375915502963, "MinimumDegradedEfficiency": 0.8605823040548797, "PartialEvents": 28}`
- Surface: `{"CondensationKg": 0.08766281753646926, "EvaporationKg": 0.09766281753646927, "FinalFilmKg": {"Z1/EXT-Z1": 0, "Z1/WIN-0": 0}, "MaxFilmErrorKg": 0, "MaxHeatErrorW": 1.7763568394002505e-15, "MaxHumidityResidualKg": 8.881784197001252e-16, "MaxLawErrorKg": 8.634591888712073e-09}`

## Frozen E4E3 resource estimate reassessment

`{"AdditionalRetainedMiB": {"covered": true, "estimate": 1336.5, "observed": 1304.3634185791016}, "DiskPeakMiB": {"covered": true, "estimate": 695.6875, "observed": 490.4140625}, "RamPeakMiB": {"covered": true, "estimate": 2032.1875, "observed": 1848.10546875}, "ScratchMiB": {"covered": false, "estimate": 2673.0, "observed": 2677.7637872695923}}`
Resource coefficients are not promoted or altered here; the fixture-specific calibration must be revisited if any estimate is exceeded.


## Multiple freezing regimes

A separate 168-hour 48-zone combined fixture cycles -10/-5/-1 C in winter. It rejects at step 6 on the predictive poorly insulated window Z1/WIN-0 outside the admitted 0..50 C liquid-film domain. No tolerance or domain widened. The frost-only isolation (same temperatures, predictive surface disabled) passes and has nonzero defrost and preheat. This is not a combined surface-ice qualification.

Frost-only audit: `{"DefrostCarrierKwh": 3.9543164187890283, "DefrostElectricKwh": 3.9543164187889905, "DefrostEvents": 420, "DegradedEvents": 240, "DepositedKg": 42.099741170152896, "FinalIceKg": 0.0745707427481795, "FrostEvents": 144, "MaxAhuEnergyResidualKwh": 1.2664193825562275e-09, "MaxAhuVaporResidualKg": 1.2449805630865285e-09, "MaxIceEnergyResidualKwh": 0, "MaxIceMassResidualKg": 0, "MaxIceSaturationError": 0, "MeltwaterKg": 42.025170427404674, "MinimumDegradedEfficiency": 0.9751208120617925, "PartialEvents": 366}`

## Native annual independent verification

Native two-zone case uses -5 C winter and +5 C warm season, synthetic verified frost parameters and .01 kg initial liquid film on actual exterior wall Z1/OP:SE-EXT-A, steam preheater available. Both modes accept 9504 hours and publish 16/16 byte-identical datasets. Independent Python audit streams ledger, thermal and ventilation JSONL, validates chronology, receipt equality, water and enthalpy, ice and liquid film, defrost device and reporting-period sums, and constitutive law at accepted temperature. Local receipt trial temperature may differ from final accepted surface temperature (up to the reported discrepancy); when the flux is inventory-capped or zero, the flux may converge without identical local trial temperatures. Use thermal state for final local temperature.

Audit: `{"condensation": 0.0, "datasetParity": {"hourly/calendar.csv": true, "hourly/coil_water_side.jsonl": true, "hourly/comfort.jsonl": true, "hourly/envelope.jsonl": true, "hourly/ledger.jsonl": true, "hourly/lighting.jsonl": true, "hourly/postings.csv": true, "hourly/thermal.jsonl": true, "hourly/ventilation.jsonl": true, "manifest.json": true, "preflight.json": true, "reporting/at_national_contract.json": true, "reporting/at_reference_projection.json": true, "reporting/device_carriers.csv": true, "reporting/monthly_carriers.csv": true, "summary.json": true}, "defrost": 0.02520613890784356, "deposition": 0.26625678645982653, "evaporation": 0.01, "finalFilmKg": 0, "finalIceKg": 0, "initialization": 744, "maxAhuEnergy": 9.528491239302675e-10, "maxAhuWater": 5.262159596952642e-10, "maxDefrostLedgerError": 0.0, "maxFilm": 0.0, "maxIceEnergyError": 0.0, "maxIceMassError": 0.0, "maxLaw": 0.0, "maxSurfaceLatentHeatError": 8.881784197001252e-16, "maxSurfaceTemperatureDifference": 0.04772579638589036, "meltwater": 0.26625678645982653, "reportedDefrostKwh": 0.01176865238383007, "reportingDefrost": 0.01176865238383007, "rows": 9504}`

Native service (reporting): `{"Z1": {"CoolingDegreeHours": 0, "CoolingInstalled": false, "CoolingUnmetHours": 0, "DeliveredCoolingKwh": 0, "DeliveredHeatingKwh": 1201.7354642914395, "HeatingDegreeHours": 1928.6625231937728, "HeatingInstalled": true, "HeatingUnmetHours": 1708, "RequestedCoolingKwh": 0, "RequestedHeatingKwh": 2604.278542497766, "UnservedCoolingKwh": 0, "UnservedHeatingKwh": 1402.5430782063152}, "Z2": {"CoolingDegreeHours": 0, "CoolingInstalled": false, "CoolingUnmetHours": 0, "DeliveredCoolingKwh": 0, "DeliveredHeatingKwh": 0, "HeatingDegreeHours": 0, "HeatingInstalled": false, "HeatingUnmetHours": 0, "RequestedCoolingKwh": 0, "RequestedHeatingKwh": 0, "UnservedCoolingKwh": 0, "UnservedHeatingKwh": 0}}`

Ordinary native heating case: 15/15 exact datasets against archived E4E3 when options match. First comparison used explicit 200 m2 area while archived E4E3 omitted area; national report differed only in area-dependent fields and HOLD wording, 14/15 exact; matched rerun passed.

## Limitations

Synthetic rather than calibrated measured exchanger/surface models; no interior surface freezing, liquid sensible heat, runoff or porous transport; no exchanger spatial frost/airflow resistance or defrost inefficiencies. Combined colder regime remains HOLD. Native predictive condensation did not occur in the two-zone export fixture; large-building direct execution provides condensation coverage if annual completes. Native combined phase-specific tamper injection and downstream rollback not newly exercised; inherited checks pass. Large-building full native export and detailed annual unmet-load/comfort metrics are not captured by the direct integrated harness; native two-zone unmet demand is measured. No monolithic build, 22-case full regression, native Windows/Rhino qualification or manufacturer calibration. No production admission.
