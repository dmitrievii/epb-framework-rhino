# Phase 4.2 Grasshopper authoring workflow

1. Create `EAW Project` and `EAW Location`.
2. Resolve one `EAW Use Profile`, then create `EAW Zone Use`.
3. Supply one closed Brep per thermal zone to `EAW Zone`; review BGF, volume, heating/cooling flags and geometry method.
4. Create opaque/window constructions with explicit U/g values.
5. Assign net opaque surfaces and window surfaces to zones.
6. Assemble `EAW Building`; review envelope completeness residual.
7. Create B 8110 ventilation and H 5059 lighting definitions.
8. Combine them in `EAW Building Systems`.
9. Create `EAW Model`; review all diagnostics before Phase 4.4 calculation.

No legacy components are used.
