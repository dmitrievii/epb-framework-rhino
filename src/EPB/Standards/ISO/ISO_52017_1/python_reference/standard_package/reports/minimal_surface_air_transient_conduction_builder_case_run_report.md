# Case run report - minimal_surface_air_transient_conduction_builder_case

Model: `surface_air_transient_conduction_builder_demo`

Status: `completed_surface_air_transient_conduction_builder_demo`

Transient conduction operators built: `1`

Unknown labels: `theta_is_1_c, theta_int_a_c`

Solved temperatures [degC]: `[20.000000000000004, 20.000000000000004]`

Maximum absolute row residual: `0.0`

This run derives Formula (4) conduction terms from one-dimensional backward-Euler operators based on Formulae (11)-(12), then inserts those terms into the existing Formula (10) surface-air builder. It still does not derive radiosity, solar geometry, controls, external surface physics, ISO 13370 ground coupling or multi-zone coupling.
