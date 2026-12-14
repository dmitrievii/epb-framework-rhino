# Extraction notes — v0.5_remaining_equations_and_source_blockers

## Source-closed table scope

This phase source-closes and materializes main-body Tables 6-29, populated/identifier/schema portions of normative Annex A, most informative Annex B tables, informative Annex C Tables C.1-C.4, and selected Annex F Tables F.2/F.4/F.5/F.6.

Annex A and Annex B are intentionally separated: Annex A is normative application-data specification; Annex B is informative default application data. Annex B/C/F values are opt-in and are never automatically promoted to national/application choices.

## Explicit table blockers retained

1. **Table B.2** — the supplied searchable extraction does not unambiguously expose the worst-case `a1` value for the evacuated tubular collector with flat absorber. The incomplete row is stored with `null`, and the public lookup rejects B.2 as incomplete.
2. **Table B.22** — one Ecodesign/EU monthly irradiance value remains typographically ambiguous in the supplied extraction. The unambiguous location rows are retained as audit evidence, but public lookup rejects B.22 as incomplete.
3. **Table F.1** — the table mixes prescribed constants with equations/procedure settings and is deferred to a procedure-focused phase rather than flattened into unverified data.
4. **Table F.3** — monthly irradiance typography inherits an unresolved extracted value; no value is inferred.

## Equation blockers retained from v0.2

- Formula (38) remains blocked pending an independently auditable transcription of factor ordering.
- Method 3 Formulas (58)-(60) remain blocked because the printed/extracted W-to-kWh presentation exposes a dimensional/conversion issue. No unstated conversion factor is inserted.
- Annex F formula census remains incomplete.

## Source tension preserved

Informative Table C.3 contains `Kpk = 0.035 kW/m2` for “other thin film layers”, while normative main Table 28 gives a Method 6 product-technical validity interval beginning at `0.04 kW/m2`. v0.3 records both source values and does not silently reconcile them.

## Validation rule

No complete source worked numerical benchmark with reference output and tolerance has been identified in the supplied standard. Smoke calculations and table lookups are not promoted to source validation examples.

## v0.4 Annex equation/procedure closure

- Normative Annex A formula census is source-closed through (A.10) and Formulas (A.1)–(A.10) are implemented. Formula (A.2) is implemented as `(16.66 + 8.33*V^0.4)/45` for the typical branch and `(26 + 13.66*V^0.4)/45` for the worst branch, with V in litres.
- Informative Annex B Formulas (B.1)–(B.10) are implemented using their source relations. Annex B remains informative and is never auto-selected as a normative fallback.
- Formulae (A.8)/(B.8) expose a source dimensional conflict: the source prints `c1` as dimensionless and `Asol` as m² while declaring a W result. The package implements only the printed numeric product and records the conflict.
- Annex F formula census now explicitly records F.1–F.9 and the duplicate Formula (F.5) label. The F.4.2 occurrence of F.5 is implemented; the F.4.3 heat-pump occurrence remains a separate blocker.
- Annex F Table F.1 and Table F.3 are source-backed implemented data surfaces. The prescribed-settings procedure materializes Table F.1 without making a legal-compliance claim.
- The F.4.1 integrated-electrical-immersion route cross-reference conflict is preserved: the printed route references F.4.4 while the corresponding later heading is F.4.5.

## Remaining source blockers after v0.4

1. Main Formula (38): factor ordering not yet source-closed to the package audit threshold.
2. Method 3 Formulas (58)–(60): unresolved dimensional/conversion presentation; no unstated factor is inserted.
3. Annex F F.4.3 duplicate-labelled Formula (F.5): dense parsed expression remains unresolved and is not silently normalized.
4. Annex B Table B.2: one worst-case collector `a1` cell is incomplete.
5. Annex B Table B.22: one monthly irradiance cell is typographically ambiguous.
\n\n## v0.5 source-blocker closure\n\n- Formula (38): factor order source-closed by reinspection; promoted to implemented.\n- Formulae (58)-(60): printed unit inconsistency retained; equation surfaces use explicit exact unit normalization and are promoted to implemented.\n- Annex F.4.3 duplicate Formula (F.5): source expression closed and implemented under a distinct audit ID without renumbering.\n- Table B.22 Ecodesign/EU row: source-closed and cross-checked against Annex F Table F.3 Average.\n- Table B.2: the published source itself omits one worst-case a1 cell. The table is fully transcribed with that cell as null; an authoritative external source is required to supply a numerical value.\n

## v0.6 Method 3 iteration and Clause 7 quality control

- Table 14 fixes the source-default final iteration indicator at `Nsol;it = 3`; the implemented default orchestration therefore makes exactly four storage calls, numbered 0 through 3, with `SOL_FINAL` true only on the fourth call.
- Clause 6.1.3.4.2 sets the proposed storage input to collector-loop output and, on the final iteration, caps the request at the literal source quantity `Qsto;sol;in,h-1` when collector-loop output is greater. v0.6 keeps that previous-hour quantity as an explicit caller input instead of silently interpreting it as previous-iteration state.
- Below the pump-power threshold immediately after Formula (57), all pre-storage heat-output quantities are zeroed before the storage call, as stated by the source. If loop output is zero, the storage bottom temperature is used as collector-loop inlet temperature.
- Annex A.3.3 presets four iterations and permits optional alternative finalization criteria, but supplies no numerical minimum-change-rate definition or tolerance. The package does not invent one; only the at-least-two-step constraint is executable for externally resolved alternatives.
- Clause 7 is implemented as reporting/evidence and deterministic PV check logic. In v0.8 the supplied CEN/TR 15316-6-6 examples are replayed as `implemented_as_validation_reference`; Clause 12 provides no validation results/tolerance, so no normative PASS is invented. The three Clause 11 spreadsheets remain `external_reference_required`.


## v0.7 Clause 8 source closure

- Clause 8 re-inspected directly from the local user-supplied PDF binary.
- Source SHA-256: `fcc2ddc6a391ae97b21d90a6d8fe80ef3a3739c8c74ee61b7c1ace8931b1ca40`.
- Source size: `2441241` bytes; PDF pages: 108.
- Clause 8 visually verified on PDF page 56 / printed page 54 after render at 160 dpi.
- The PDF itself is not redistributed inside the software package.
- Method 6 phrase “same range or order” has no numerical threshold in the source and remains qualitative/manual review after the required comparison.


## v0.8 companion Technical Report resolution

- Supplied source: `PD CEN/TR 15316-6-6:2017`, SHA-256 `9df759c6217660e3cc7db9c009f5c621c201d4136cf8b10c65844bc73bdc4c52`, 1619518 bytes, 48 PDF pages.
- The TR is informative and states that it contains no normative provision.
- Worked examples in Clause 8 are registered as validation references; Clause 12 explicitly states that no validation-test results are available.
- Cross-document conflicts (Method 2 formula numbering/Hloop/Vsto;sol and Method 3 auxiliary branch/unit behavior) are preserved in `data/companion_tr_validation_reference.json`.
- The three .xlsm files listed in Clause 11 remain `external_reference_required`.
