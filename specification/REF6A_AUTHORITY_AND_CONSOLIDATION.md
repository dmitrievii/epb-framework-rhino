# REF6A — source authority and consolidation

Scope: adjudication of accumulated REF5 issues, not an official interpretation or an audit of every equation of every standard. Published edition-specific fixture inputs and validation values outrank saved third-party project states. Numeric parity alone cannot grant statutory admission. Production archive REF5E stays frozen.

## Implemented
- H5056ExecutionContext.Validate: canonical production context only (provenance text excepted), explicit validation-only switches, reject unknown demand boundary. Existing guards retained. This is a context guard, not a proof of every posting entry point.
- H5050ReferenceElectricityExpenditure: pure service allowance operator from OIB Leitfaden September 2025 §2.1. On a common annual energy basis, eAWZ_s=(E_ref,s+E_aux,ref,s)/Q_useful,s; allowable electricity=eAWZ_s*Q_useful,s. Inputs must use the correct service of the combined air-water reference equipment. Reject zero denominator instead of inventing a convention. No integration into final energy posting or admission. A receipt is not a physical generator.

## Target architecture (not implemented by this stage)
1. Edition-specific typed scenario materializer: actual RK/SK, reference RK/SK and maximum RK/SK. Reference equipment explicitly resolved from OIB rather than copied from actual equipment. Validation data and independent AP states stored separately.
2. Unique physical equipment and service graph: component ID, scope/owner, multiplicity, installed rating, calculation rating, connections, storage volume/location, service ownership. Shared network only once. Existing H5056ResolvedHeatingEquipment and H5056GeneratorServiceOwnership are starting contracts, not a complete graph.
3. Climate authority: explicit measured hourly/site source or Annex C method; independent daily heating-day and hourly class arrays; integer class midpoints, no archived AP histograms in production; unresolved interpretation blocks affected route.
4. Building and thermal service boundary: H5050 Eq68-77 actual vs allowable gamma, separate reference ventilation, heating fraction vs calendar, recoverable losses, Qstar for H and TW. H5056FullSystemCalculator coordinates established kernels.
5. Generator dispatch: one physical rating/runtime; H5056HeatPumpGenerationCalculator for valid interval occupancy and source pump boundary, combined boiler operator, H5056ChpSourceSemantics fail-closed when missing input. Never extrapolate FC > 1 to achieve parity.
6. Carrier ledger: final fuel/drive, auxiliaries, generation, export and self-consumption; separate direct-electric eAWZ allowance projection, no posting into physical generator ledger. H5050EnergyFlowFactory and H5050SharedPhysicalGeneratorLineage are existing entry points for follow-up review.
7. Release: source-qualified operators and independent monthly component evidence; no environment-variable diagnostics or imported outputs in production; explicit admission receipt; fresh H5056 113 and H5050 44 campaign and Rhino native validation before production release.

External primary sources: OIB-Richtlinie 6 September 2025 §8, https://www.oib.or.at/wp-content/uploads/oib-rl_6_september_2025.pdf ; OIB Leitfaden Energietechnisches Verhalten September 2025 §2.1, https://www.oib.or.at/wp-content/uploads/oib-rl_6-leitfaden_september_2025.pdf . Library sources ÖNORM H5056-1/-2:2025, H5050-1:2025, H5050-2:2026-11-01, B8110-5:2025. No licensed source PDFs redistributed.
