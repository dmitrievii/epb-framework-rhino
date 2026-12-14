# B 8110-6-1 thermal-storage kernel contract

## Normative scope

This kernel implements ÖNORM B 8110-6-1:2025-10:

- equation (77): `tau = C / (L_T + L_V)`;
- equation (78): `C = f_BW * V`.

## Effective heat capacity

The heat capacity is resolved independently for every temperature zone.

### Simplified mass-class route

Equation (78) uses:

| Construction mass class | `f_BW` |
|---|---:|
| Light | 10 Wh/(m³·K) |
| Medium | 20 Wh/(m³·K) |
| Heavy | 30 Wh/(m³·K) |

The zone conditioned gross volume is used without hidden area or volume conversion.

### Explicit route

For `ConstructionMassClass.ExplicitHeatCapacity`, the prepared project value is interpreted as `kJ/K` and converted to `Wh/K` by division by `3.6`.

The explicit value is expected to originate from a documented B 8110-3 calculation or another accepted upstream preparation route. This kernel does not derive effective heat capacity from material layers.

## Time constants

Time constants are calculated separately for:

- every zone;
- every month;
- heating conductances;
- cooling conductances.

For each month:

`tau_h = C / (L_T,h + L_V,h)`

`tau_c = C / (L_T,c + L_V,c)`

A dedicated `MonthlyValues<TimeConstantHours>` type is used. It is not interchangeable with monthly duration in `h/month`.

## Multi-zone rule

Zone time constants are authoritative for the later utilization-factor and demand kernels. The building-level aggregate time constant is retained only as an audit and reporting quantity:

`tau_aggregate = sum(C_zone) / (sum(L_T,zone) + sum(L_V,zone))`

It must not replace separate temperature-zone balances when zone setpoints differ by the normative zoning criterion.

## Preconditions

- every project zone has exactly one transmission result;
- every project zone has exactly one ventilation result;
- `C > 0`;
- `L_T + L_V > 0` in every month;
- building and zone conductance vectors close within deterministic floating-point tolerance.

## Units and rounding

- `C`: Wh/K;
- `L_T`, `L_V`: W/K;
- `tau`: h.

No intermediate rounding is applied.
