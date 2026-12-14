# Case run report - minimal_surface_air_internal_longwave_radiosity_builder_case

Model: `surface_air_internal_longwave_radiosity_builder_demo`

Status: `completed_surface_air_internal_longwave_radiosity_builder_demo`

Internal long-wave surfaces linearized: `2`

Unknown labels: `theta_is_1_c, theta_is_2_c, theta_int_a_c`

Solved temperatures [degC]: `[20.0, 20.0, 20.0]`

Maximum absolute row residual: `0.0`

This run derives Formula (29)-(30) internal long-wave radiosity terms as a tangent-linear surface-to-surface operator, then inserts those terms into Formula (4) surface rows and the Formula (10) global balance. It still does not derive view factors from geometry, perform nonlinear radiosity iteration, derive solar projection/shading, controls, ISO 13370 ground coupling or multi-zone coupling.
