# Strict ground element node mapper — v0.93

The public ground route is strict-only. ISO 13370 must supply the effective resistance, fixed-ground resistance, virtual-ground resistance, ground-floor areal capacity, fixed-ground areal capacity, mass distribution class, and virtual ground temperature.

The ISO 52016-1 package then maps these fields through Eq. 48, Eq. 49, and Eq. 50. Equivalent-boundary ground fields are no longer accepted in the public `GroundBoundaryContract` schema.

Required fields:

```text
effective_thermal_resistance_m2k_w
ground_layer_thermal_resistance_m2k_w
virtual_ground_layer_thermal_resistance_m2k_w
areal_heat_capacity_j_m2k
ground_areal_heat_capacity_j_m2k
mass_distribution_class
virtual_ground_temperature_c
```

Rejected fields in strict mode:

```text
heat_transfer_coefficient_w_k
equivalent_boundary_temperature_c
equivalent_boundary_temperature_c_series
```

The compatibility carrier in the future matrix facade may store the Eq. 49 combined virtual-ground conductance in an `hce`-like slot, but it must be tagged as virtual-ground conductance, not as physical outdoor convection.
