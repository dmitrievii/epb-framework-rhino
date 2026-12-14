# WP-23 R2 — Canonical Domains & Physical Ownership

This is a **source-backed architecture and reference owner gate**, not a production reimplementation of the hourly solver. C# physical implementations, GH GUIDs, persisted keys, and public APIs are unchanged.

Run Python 3.10+ with networkx:

```bash
python tools/wp23_domain_ownership/replay.py --root . --out WP23_R2_RESULTS
```

The replay regenerates R1 source inventory first, asserts R0 SHA-256 for 2517 tracked source/contract files, verifies 67 quantity records, preserves 83 temporal dependencies, anchors 32 operation/guard call sites, checks 188 naming candidates remain migration-gated, tests the R2 domain model (20 tests), tests an **independent synthetic reference ledger** (24 tests), and produces offline HTML.

**Important distinctions:**
- `SOURCE_GUARD_PRESENT` verifies only that the check exists in C#, not that it protects all routes.
- A `physical_owner` derived from R1 is a **candidate** owner until runtime exclusive production is proven for the route and device.
- An internal transfer (pump heat to water, emitter heat, AHU useful coil heat) is **not another purchased carrier**.
- Austrian ÖNORM regulatory results are estimates/assessments from the common physical origin and cannot issue a competing purchased-energy receipt.
- The synthetic gate is not wired into the production `StageCCalculateRuntime`. Full same-hour shared AHU+zone plant, complex networks and all-device ledger closure remain HOLD.
- C# build and native Rhino `.gh` replay need a .NET/Rhino environment; this source-only audit does not claim those passes.
