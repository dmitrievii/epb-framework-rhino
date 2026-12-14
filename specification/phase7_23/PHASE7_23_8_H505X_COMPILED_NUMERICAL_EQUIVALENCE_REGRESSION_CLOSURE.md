# Phase 7.23.8 — H505x Compiled Numerical Equivalence & Regression Closure

Phase 7.23.8 converts the structural 7.23.7 closure into executable evidence.

## Invariant
Two authoring paths are numerically equivalent when they describe the same canonical physical node identity/ownership and retain the same lossless typed H505x authoring payload. The canonical adapter must then release byte/fingerprint-equivalent H5056, H5057 and H5058 definitions, and Calculate must consume those definitions without rematerialization.

The executable regression constructs a normal preset-authored Stage-G system, re-authors the same canonical physical graph as a distinct canonical authoring instance, resolves both through the 7.23.6 adapter, and proves equality of H5056/H5057/H5058 numerical inputs, capability projection and the exact payload presented to Calculate. A deliberately divergent model is rejected by the 7.23.7 fail-closed gate.

## Compile repair discovered by the closure
The 7.23.7 source contained a GRASSHOPPER_STUBS compile defect: `plan` was branch-local but referenced after the preprocessor branch. 7.23.8 carries the adapter in a branch-independent `canonicalH505xNumericalAdapter` local. No production semantics changed.

## Scope boundary
This phase proves compiled adapter/Calculate-boundary numerical equivalence and retained regression compatibility. It does not claim native Windows/Rhino UI acceptance, and it does not claim an independent second implementation of the H505x equations. Both equivalent authoring paths intentionally execute the same preserved H505x numerical implementation after the canonical gate.
