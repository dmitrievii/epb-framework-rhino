# Stage 7.2R9 — Native Hourly Circuit Generation & Pump–Thermal Feedback

## Executable path (implemented)

`Frozen Zone Manager pump/network/routing` + independently solved per-hour emitter/distribution thermal duty for **both SITE and REFERENCE** → `Stage72R9NativeHourlyCircuitGenerator` → `Stage72R8NativeHourlyHydraulicSolver` (independent hydraulic replay) → `Stage72R7NativeHourlyHydraulicAdapter` (effective R3 physical power operator) → `Stage72R6NativePumpSourceClosure` (unique owner per PumpId and hour) → R4/R5 independent H5050 device-ownership audits.

R9 *does not create* independent hourly thermal service demand from monthly H5056/H5058 data. The source must supply a full year of `OriginalCircuitHour` entries for each explicit circuit and each climate. The ordinary national Calculate does **not** yet supply such rows automatically; production H5050 Closure remains HOLD. The model can transport `Stage72R9NativeHourlyCircuitSourceYears` to Calculate **if a genuine native hourly solver fills it**, but there is no synthetic fallback.

## Physical model

For a one-hour interval with independently calculated positive terminal thermal energy `Q_useful` and distribution exchange `Q_pipe`, and frozen supply-return temperature difference and water properties:

- `Q_duty = Q_useful + Q_pipe` (kWh);
- `Vdot_circuit [m3/s] = Q_duty [kWh] * 1000 / (rho [kg/m3] * cp [J/(kg K)] * ΔT [K])`;
- `Vdot_pump = SUM(Vdot_circuit)` across its physical fluid branches;
- `Δp_pump [Pa] = Δp_design * (Vdot_pump / Vdot_design)^2` for the explicitly authored quadratic-equivalent variable-speed network;
- `E_hyd [kWh] = Δp_pump * Vdot_pump / 1000 * 1 hour`;
- `E_el [kWh] = E_hyd * frozen normative expenditure factor`;
- thermal pump-work and motor losses are distributed to `FLUID`, `ZONE`, or `AMBIENT` according to explicit, validated frozen topology;
- Heating/DHW source thermal energy `Q_source = Q_duty - Q_pump,fluid`;
- Cooling extracted source energy `Q_source = Q_duty + Q_pump,fluid`.

**Shared pump common header:** Only if `PumpRouting.CommonHeaderEvidence` begins `HYDRAULIC_NETWORK:VERIFIED_FULLY_MIXED_HEADER:` may its thermal enthalpy flow be assigned to branches in proportion to physical branch volumetric flow. This is heat transported by the same fluid at a verified mixing node. It is **not** a proportional allocation of electricity, generator fuel, storage discharge, or H505x final-energy posting to Heating/DHW. All electricity is recorded once per physical `PumpId` and hour in R6. The source `Hour.PumpElectricKwh` is always zero.

The model excludes pump curves beyond the frozen quadratic network, intermittent duty cycles shorter than a whole hour, pressure-limited operation, differential hydraulic circuits with control valves, standalone mass balance and dynamic network state. Unsupported conditions must be blocked rather than replaced by a default coefficient.

## Frozen Zone Manager authoring

`Systems → Heating → Devices & H505x → Common-header heat routing (R9)` supplies optional text rows with syntax:

`PumpId|HYDRAULIC_NETWORK:VERIFIED_FULLY_MIXED_HEADER:<evidence>|MotorZoneCircuitId; ...`

For a single physical circuit, the `HYDRAULIC_NETWORK:` evidence may identify a unique line. For `MotorLossDestination=ZONE`, the third field must name a frozen circuit whose distribution zone matches the pump installation zone. For other loss destinations the third field is empty. Every authored physical pump must appear exactly once in routing and in R6 and R8 typed controls. No monthly-to-hour interpolation is implemented. The field is serialized/deserialized and included in system fingerprinting.

## Thermal feedback to ISO 52016

Hourly physical receipts include terminal heating/cooling, distribution-to-zone exchange, and motor loss to the pump installation zone. `Stage72SharedThermalServiceLedger` independently checks source first-law closure. True *dynamic* feedback needs an **independent ISO 52016 post-pump run** with the emitted thermal zone flows, not merely copying source contributions to a second list. `SourceYear.IndependentlySolvedIsoZoneHours` is therefore optional and requires `ISO52016:POST_PUMP_FEEDBACK:` provenance; the physical ledger checks every actual zone/hour against its receipts. Missing or inconsistent evidence means NO ISO coupling claim. This implementation does not create the ISO 52016 re-solve and does not modify zone temperatures implicitly.

## H5050 and certification

Only R6/R4/R5 may verify pump and other device electricity against original H5050 rows; R9 does not add or subtract electricity from native H5050 final energy. An H5050 numerical total by itself cannot establish physical ownership. `Stage72R9ProductionH5050Closed` stays false unless both (a) complete electrical ownership and (b) independently verified ISO feedback and (c) independently reconciled national service postings are present. The currently supplied standard national Calculate does not meet all three criteria automatically: **HOLD, not certification**.

## Runtime inputs / output

- `EawCalculationRequest.NativeHourlyCircuitSourceYears`: two independent `SourceYear` series, each with exactly `8760` or `8784` records per circuit, frozen identity, and native-hourly evidence.
- `EawCalculationRequest.NativeHourlyPumpThermalRoutings`: frozen authoring evidence from the SAME Zone Manager System Set.
- `EawOrchestrationResult.NativeHourlyCircuitGenerationAudit`: conditional, non-posting R9 result.
- All existing R8/R7/R6/R4/R5 surfaces remain unchanged. Supplying multiple owners for the same hourly source is rejected.

## Missing production steps

1. Emit full SITE/REFERENCE `OriginalCircuitHour` series automatically from production ISO 52016 + emission, distribution, DHW and cooling schedules (including initial hour alignment and year leap cases).
2. Couple pump heat and distribution gains back into ISO 52016 zone temperatures and re-run the thermal equations dynamically with an explicit convergence/causal state contract.
3. Couple physically identified storage, hydronic distribution, generator supply and heat dispatch; verify state conservation and non-overlapping sources.
4. Establish independent H5050 native component/device identities, R4/R5 acceptance and exact national service posting across all electrical consumers.
5. Qualify additional real-world hydraulic control laws and execute real Windows/Rhino 8 validation.

Stage 7.2R9 is **a validated physical coupling substrate**, not completed production H5050 normative closure.
