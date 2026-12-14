# Phase 7.23.11 Repair6 — PV Orientation Invalidation

Cumulative repair for Rhino orientation-only edits of referenced photovoltaic surfaces.

## Contract

- PV orientation remains defined by the signed active BrepFace normal.
- `BrepFace.OrientationIsReversed` is part of PV semantics and must not be flattened to the underlying natural Surface normal.
- Referenced geometry is reloaded from `RhinoDoc` by persistent `ReferenceID` during PV solve.
- An orientation-only Rhino edit must invalidate the PV component even when the geometric shape did not change.
- The native Stage-D PV component therefore compares an orientation-sensitive live-reference token at `Rhino.Commands.Command.EndCommand` and schedules `ExpireSolution(false)` when the token changes.
- `EAW-STAGED-PV-107` identifies the active watcher and current token prefix.

For a vertical surface, Flip changes azimuth by 180° and reverses the active normal while tilt remains 90°.
