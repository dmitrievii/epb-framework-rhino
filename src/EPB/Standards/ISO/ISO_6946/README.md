# EN ISO 6946 — EPB M2-5

## Phase 7.1 implementation boundary

`IVANCALC.Epb.Iso6946` is the country-neutral steady-state construction thermal-property kernel for EPB module M2-5. It is intentionally independent from the AT2025 monthly demand kernels.

Primary source used for this phase: EN ISO 6946:2017 / ISO 6946:2017, corrected version 2021-12, as identically adopted in ÖNORM EN ISO 6946:2023-12-15. ISO/TR 52019-2:2017 is used only as informative explanation and validation evidence.

## Supported production surface

The implementation covers the standard's simplified calculation surface and applicable normative annex routes:

- homogeneous layers and components;
- combined homogeneous/inhomogeneous components with explicit upper/lower-limit applicability checks;
- conventional and explicit surface-resistance routes;
- unventilated, slightly ventilated and well-ventilated air-layer routes;
- detailed large and small air-space calculations;
- simplified naturally ventilated roof-space and other unheated-space routes;
- tapered layers;
- corrections for air voids, mechanical fasteners and inverted roofs;
- raw calculation values separated from reporting rounding;
- explicit Annex-A/Annex-B choice policy rather than hidden defaults.

The machine coverage register contains 39/39 numbered equation surfaces and 28 table/context/choice surfaces represented by executable calculations, typed contracts or explicit policy metadata.

## Corrected-edition guards

Two corrected-edition details are protected by discriminating tests:

- ventilation opening area `A_ve` is expressed in mm²;
- the simplified mechanical-fastener correction uses `d0` as corrected in the 2021-12 text.

## Scope routing / fail-closed dependencies

The generic construction contract has an explicit scope kind. ISO 6946 rejects or routes excluded scopes instead of calculating a plausible substitute:

- doors and windows / other glazed units → future EN ISO 10077;
- curtain walls → future EN ISO 12631;
- ground-contact components → future EN ISO 13370;
- intentionally air-permeable components → outside ISO 6946 scope;
- detailed thermal-bridge cases outside the simplified method → ISO 10211;
- general unheated-space heat transfer where the ISO 6946 simplification is not applicable → ISO 13789.

Design thermal conductivity or resistance is an explicit input with provenance. Future ISO 10456 integration can become an upstream provider without changing the ISO 6946 equation kernel.

## AT2025 / OIB specialization

AT2025 keeps its validated national calculation chain. EN ISO 6946 supplies a new optional physical-U source for eligible outdoor opaque constructions; it does not replace B 8110-6.

OIB preset U-values retain their deliberate dual role:

1. legal maximum/reference values for OIB assessment; and
2. fallback physical surface U-values when neither a project override nor a resolved standard-calculated construction U is supplied.

For outdoor wall, roof/exterior ceiling and floor-over-outdoor-air the physical-U priority is:

`scalar project/product U override > resolved standard-calculated construction U > OIB preset fallback U`.

Ground-contact elements remain on the existing AT2025/OIB route until EN ISO 13370 is integrated.

## Grasshopper authoring

`Opaque Construction` can now calculate its physical U from material layers using EN ISO 6946 when no explicit U is supplied. The full standard result, source kind and provenance remain attached to the object.

`Physics Override` accepts calculated wall, roof and exterior-floor opaque constructions in addition to scalar U overrides. Scalar overrides retain higher priority.

The generic C# layer model already distinguishes solid/material and air layers. A dedicated public Grasshopper Air Layer authoring component is not required for the Phase 7.1 C# closure and can be added as a later UX expansion without changing the kernel.

## Validation

- compiled C# ISO 6946 checks: 103 PASS;
- ISO/TR 52019-2 Annex M.1 worked-example replay is included;
- supplied independent Python validation package: 188/188 PASS (secondary evidence only; not a runtime dependency);
- generic EPB foundation and affected Grasshopper/BuildingIntegration regressions are part of the Phase 7.1 gate;
- AT2025 B 8110/H505x regressions remain independent and are rerun to prove no numerical mutation of the national kernels.
