# Case run report - minimal_surface_air_derived_air_balance_terms_case

Model: `surface_air_derived_air_balance_terms_builder_demo`

Status: `completed_surface_air_derived_air_balance_terms_builder_demo`

Derived known air heat-flow [W]: `980.0`

Derived air-temperature coefficient [W/K]: `-49.0`

Unknown labels: `theta_is_1_c, theta_is_2_c, theta_int_a_c`

Solved temperatures [degC]: `[20.0, 20.0, 20.0]`

Maximum absolute row residual: `0.0`

This run derives Formula (3) air-balance known and linear terms from Formula (32) ventilation, convective internal gains, Formula (25) solar-to-air heat flow, Formulae (17)-(18) thermal bridges, ventilated-air-layer heat flow and an explicit sensible-load convective split. It does not derive airflow rates, schedules, load-control solvers, solar geometry, thermal-bridge coefficients, ground coupling or multi-zone coupling.
