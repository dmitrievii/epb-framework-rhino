# REF1 canonical observation and calculation-trace contract

## Implemented now
- Raw files, hashed provenance, edition and calculation-run identity, normalized external observation keys and explicit scenario mapping. Observations are never production inputs or normative targets. Unmapped/missing data is distinct from numeric zero.
- `epb-canonical-trace.csv`: non-posting projection of 792 monthly states (66 receipt vectors), retaining source field, scenario, unit, source SHA, service, quantity and ownership uncertainty. The carrier is identified only where supported (auxiliary electricity). No individual device ownership is manufactured from an aggregate. Negative intermediate generation losses are retained, not clipped. These observations must not be summed as an energy ledger.
- `compare_2025.py`, `crosscheck_and_trace.py`, `compare_pv.py`: separate vendor ingestion, explicit reference mapping, and independent arithmetic comparison. Retain the immutable oracle. Compiled REF1 test exercises the existing external monthly conversion-factor admission path; no production kernel edits.

## Next architectural increments (not yet implemented)
1. Introduce canonical typed scenario plans in the orchestration layer (edition, climate, envelope, ventilation, equipment, demand state, independently identified temperature-frequency policy); migrate diagnostic modes to explicit plan strategies, with numerical parity tests.
2. Add typed operator timebases: calendar, heating days, fractional heating period, generator equivalent, compressor runtime, storage/exchanger charging, circulation and fan schedule. Do not confuse equivalent runtime and physical capacity.
3. Replace per-carrier reporting projections with a shared non-posting typed service/ownership projection. Parent flow IDs, component IDs and allocation provenance must prevent duplicate posting; unresolved service and equipment identity must fail visible. Keep physical hourly and normative monthly pathways separate.
4. Provide a standard trace export from these operators; explicit quantity/unit, equation/source reference, scenario ID, service, carrier, owner and period. Validate against official and vendor observations without feeding reference values into the forward solver.
5. Migrate versioned UI/equipment schema separately; use descriptive typed names, not vendor generic fields. Preserve zone emitter versus building generator/distribution/storage ownership.

The full numerical source and existing production defaults are unchanged in REF1. The trace adapter is a validation-side architectural foundation, not a finished production refactor.
