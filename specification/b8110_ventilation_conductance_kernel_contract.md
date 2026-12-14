# B 8110-6-1 ventilation-conductance kernel contract

## Scope

The kernel implements section 7, equations (16) to (46), and returns monthly sensible ventilation
conductances in `W/K`. It does not calculate fan electricity, supply-air heating/cooling, humidification,
or auxiliary energy; those belong to H 5057.

## Input dependencies

```text
PreparedEawProject
+ BuildingGeometryResult
+ resolved B 8110-5 usage profiles
+ optional H 5057 monthly RLT transfer
+ VentilationCalculationOptions
```

Every use zone must have exactly one ventilation definition and exactly one air-tightness definition.

## Effective volume

For each use zone:

```text
V_V,zone = BF_zone * 2.6 m
```

The zone values are summed for reporting. The selected `BF` basis comes from the geometry kernel and
is preserved in the trace.

## Residential branch

- natural ventilation uses equations (18) and (19);
- mechanical/mixed ventilation uses equations (20) and (21);
- `n_Inf` is selected by equations (22) to (24);
- residential moisture recovery is applied by equation (27) and capped at one;
- `eta_WRG,eff` and total-system efficiency use equations (25) and (26);
- without heat recovery, `V_V,mL` is set to zero for the B 8110 balance and the full effective volume is
  evaluated through the natural-volume term;
- insufficient declared mechanical airflow is an error by default and may be downgraded to a warning
  only by an explicit calculation option.

## Non-residential branch

- monthly natural air-change rates use equations (36) to (39);
- natural conductances use equations (40) and (41);
- RLT air-change rates are imported from H 5057 through the transfer contract and used in equations
  (42) and (43);
- total-system efficiencies use equations (44) and (45);
- infiltration uses equation (46).

For night ventilation, the maximum of hygienic and night rates is used. The minimum daily overlap
implied by `t_Nutz,d + t_NL,d > 24 h` is subtracted once, preventing double counting for 24-hour use
profiles.

## Summer bypass

A summer bypass sets the heat-exchanger contribution to zero for cooling. It does not erase a separate
EWT cooling contribution; equation (45) is still evaluated with `Phi_WRG = 0` and the supplied
`eta_EWT,c`.

## Mixed-system infiltration policy

For a mixed naturally/mechanically ventilated use zone, equation (46) is allocated to the mechanically
served volume. The natural fraction already carries the prescribed natural air-change rate. This avoids
an immediate double count but remains a named validation policy until all relevant B 8110-6-2 cases
are integrated.

## Outputs

- effective, mechanical and natural zone volumes;
- monthly natural and mechanical air-change rates;
- monthly natural, mechanical and infiltration conductances;
- monthly total heating and cooling conductances;
- efficiency decomposition;
- per-zone and per-definition aggregation;
- diagnostics and normative calculation trace.

## Numerical policy

- no intermediate rounding;
- all inputs must be finite;
- monthly vectors contain exactly 12 values;
- negative RLT air-change transfers are rejected;
- total-system efficiencies outside the supported physical range are rejected;
- calculation is non-throwing for model/data errors and returns diagnostics.
