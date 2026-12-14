# Phase 7.23.7 — H505x End-to-End Closure

Phase 7.23.7 closes the production handoff from the canonical technical-system graph to the H5056/H5057/H5058 numerical inputs consumed by Calculate.

## Closed production route

`Zone Manager -> canonical physical graph -> 7.23.6 capability gate -> retained typed H505x payload -> EPB Model -> Calculate / Stage-H -> H5056/H5057/H5058`.

The EPB Model now retains `CanonicalH505xNumericalAdapter`. AT_NORMATIVE assembly applies the adapter payload directly. HOURLY_EPW retains the same adapter and Stage-H replaces the legacy Systems rematerialization for H5056/H5057/H5058 with the canonical-gated definitions before downstream execution.

Calculate asserts that any retained canonical adapter is calculation-ready and that the model H5056/H5057/H5058 payload fingerprints remain identical to the adapter. Divergence is fail-closed. No preset name, UI label, `TechnologyId`, or legacy rematerialization may silently replace a canonical-gated numerical payload.

## Equivalence invariant

Preset-authored and manually authored physical topology are numerically equivalent at the H505x boundary when they resolve to the same lossless typed H505x definitions: the adapter releases those exact definitions, and Calculate consumes those exact definitions. The numerical standard implementations are unchanged from the preserved H505x baseline.

This source package verifies the invariant structurally and by retained source hashes/static gates. The current execution environment has no `dotnet` executable, so a fresh compiled/native numerical replay was not executed here and is not claimed as evidence.
