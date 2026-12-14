# IVANCALC Generic EPB Layer — Phase 7.9

The generic EPB layer exists **beside** the validated AT2025 implementation. Phase 7.9 integrates the existing country-neutral EN ISO 52016-1 solver package; it does not replace the Austrian B 8110/H 505x production chain and does not silently activate an hourly AT2025 calculation route.

## Ownership rules

1. **Standard owns formulas.** A standard is implemented once; adapters only transfer typed data.
2. **EPB module is a functional address.** M1..M12 and sub-module references do not duplicate formula code.
3. **Profile selects standards/editions and coupling.** `AT2025` remains the validated Austrian specialization.
4. **Regulation consumes EPB results.** OIB RL6 is not a generic EPB calculation kernel.
5. **Validation sources are not production sources.** Validation workbooks/fixtures remain immutable evidence.
6. **Time basis is explicit.** EN ISO 52016-1 adds a generic hourly zone-solver route and a preprocessed monthly route; AT2025 remains monthly unless a later national adapter explicitly opts in.
7. **No hidden preprocessor semantics.** Design/IAQ airflow is not actual airflow; element heat capacity, mass class, solar properties and strict ground-node fields remain explicit unless a validated upstream owner supplies them.

## Repository topology

- `src/EPB/Core` — country-neutral contracts and calculation-graph foundation.
- `src/EPB/Modules` — machine-readable EPB M1..M12 catalogue.
- `src/EPB/Standards` — country-neutral standard implementations.
- `src/EPB/Profiles/AT2025` — descriptor for the validated Austrian specialization.
- `src/IVANCALC.Eaw.Normative.At2025/Standards/AT` — existing validated Austrian formula owners.
- `src/IVANCALC.Eaw.Normative.At2025/Regulations/AT` — OIB RL6 regulatory code.

## Integrated generic standards

- EN ISO 6946 — M2-5 opaque construction thermal resistance/U-value, Phase 7.1.
- EN ISO 10077-1 — M2-5 simplified window/pedestrian-door thermal transmittance, Phase 7.2; Part 2 detailed route remains external.
- EN ISO 13370 — M2-5 ground heat transfer, Phase 7.3.
- EN ISO 14683 — M2-5 simplified/default linear thermal bridges, Phase 7.4.
- EN ISO 13786 — M2-9 dynamic thermal characteristics/thermal mass, Phase 7.5.
- EN ISO 52022-1/-3 — M2-8 glazing and solar-protection solar/daylight properties, Phase 7.6.
- EN ISO 52010-1 — external climate conversion, solar geometry and irradiance transposition, Phase 7.7.
- EN 16798-1 — M1-6 indoor environmental conditions and operating/use profiles, Phase 7.8.
- EN ISO 13789 — M2-5/M2-6 transmission and ventilation heat-transfer aggregation, Phase 7.8.1.
- **EN ISO 52016-1 — M2-2/M2-3/M2-6 and M3/M4/M6/M7 load interfaces, Phase 7.9.** The existing standalone v0.96 audit package is retained as frozen traceability/validation evidence. Native C# exposes a one-zone hourly matrix facade, strict ground-node mapping, typed preprocessor adapters and the v0.96-equivalent preprocessed monthly helper route.

## EN ISO 52016-1 validation boundary

The standalone source inventory is retained without inflating its claim:

- 608 equation/formula/procedure rows classified: 598 implemented, 5 implemented-as-data, 5 external-reference-required, 0 unresolved;
- 151 tables classified: 138 implemented/reference-data, 13 validation-only, 0 unresolved;
- BEST600 and BEST940 cached-XLSM hourly/monthly equivalence remains PASS evidence;
- BEST900 Clause 7.2 remains unresolved and BEST640 remains pending;
- raw-workbook-to-monthly-output validation and long-unoccupied-period monthly execution remain blocked;
- no final multi-case Clause 7.2, whole-standard validation, or legal certification claim is made.

The next generic standards target is EN ISO 52017-1.
