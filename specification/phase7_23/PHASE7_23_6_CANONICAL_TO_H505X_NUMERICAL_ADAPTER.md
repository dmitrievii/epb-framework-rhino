# Phase 7.23.6 — Canonical → H505x Numerical Adapter

The Stage-G production seam now resolves in the forward direction: **canonical physical ownership/topology → H505x capability validation → retained typed H505x numerical definitions**.

Canonical node IDs are the ownership gate. H5056/H5057/H5058 payloads are released only when their 7.23.4 bindings resolve to nodes present in the canonical model. Missing bindings or missing canonical nodes fail closed and are reported as `Unsupported` / `Incomplete`; the adapter does not infer topology from preset names, UI labels or technology strings.

Numerical coefficients and normative provider-specific fields remain owned by the exact typed 7.23.4 payload. This phase therefore changes the production direction without lossy reconstruction of H505x data. The physical editor remains provider-neutral.

This phase exposes the adapter on `EawZoneAssignmentPlan.CanonicalH505xNumericalAdapter`. Stage-H/Calculate replacement and preset-vs-manual numerical equivalence closure remain separate acceptance work for 7.23.7; no hidden fallback from a failed canonical gate is introduced in the adapter.
