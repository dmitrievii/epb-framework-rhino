# B 8110-6-1 transmission-conductance kernel contract

## Scope

This release implements the conductance layer before monthly temperature differences are applied.
It therefore calculates `L_T,h` and `L_T,c` in W/K, but not monthly `Q_T` in kWh.

Implemented equations:

- (2): detailed total conductance assembly;
- (3): direct exterior area/U sum;
- (4) to (7): detailed unconditioned-space subcalculation from prepared aggregate components;
- (8): linear thermal bridges;
- (9): repeated point thermal bridges;
- (10) and (11): simplified heating/cooling conductance;
- (12) and (13): temporary percentage-default bridges;
- (14) and (15): post-catalogue percentage-default bridges;
- (104): normalized mean conductance, exposed for audit.

## Prepared-input boundary

The kernel consumes already prepared:

- net opaque areas;
- gross transparent opening areas;
- U-values;
- heating and cooling temperature-correction factors;
- bridge lengths and psi-values;
- point counts and chi-values;
- optional detailed ground conductance;
- optional detailed unconditioned-space aggregates.

It does not calculate U-values, psi-values, chi-values or ground coupling from construction layers.

## Simplified path

For each heating/cooling case, envelope elements are grouped as follows:

- `OutdoorAir` -> `L_e`;
- `UnconditionedSpace` -> `L_u`;
- `Ground` -> `L_g`;
- conditioned adjacency -> excluded.

Opaque elements use the prepared case-specific factor. Transparent elements use factor 1.0 because
opaque and transparent elements both carry independent heating and cooling correction factors.

## Detailed path

`L_e` is calculated from direct exterior project elements. `L_g` is a prepared scalar produced by an
upstream detailed ground module. Every unconditioned space provides the area/U, length/psi and chi
aggregates on both sides, volume and air change. The kernel evaluates equations (4) to (7).

The detailed path accepts explicit thermal bridges only. Percentage defaults belong to the simplified
path. Because the current detailed aggregate contract has no zone mapping, detailed results are exposed
at building and boundary level and the zone-result collection is intentionally empty.

## Thermal-bridge policies

`ExplicitValues` uses equations (8) and (9). Signed values are preserved unless the caller explicitly
selects `ExcludeNegativeValues`, corresponding to the simplified selected-bridge rule.

The percentage-default methods calculate one whole-building combined `L_psi + L_chi`. Zone values
are allocated proportionally to base zone conductance for reporting only and are not separate
normative zone calculations.

## Numerical policy

- no intermediate rounding;
- deterministic collection order;
- finite prepared inputs required;
- negative total conductance is rejected;
- percentage-default lower bound evaluated with `max(candidate, 0.1 * base conductance)`;
- final display rounding remains outside the kernel.
