"""Monthly solar heat-gain helpers for ISO 52016-1 Clause 6.6.8.

The functions in this module calculate the monthly solar-gain terms needed
by the Clause 6.6.4 monthly energy-need block. They implement Equations
(120) to (125) and expose audited Annex A/B metadata needed by the solar
absorption, sky-view-factor, and sky-temperature-difference inputs.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from typing import Any


def _as_float(value: float, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_non_negative_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _as_unit_interval_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _doc(summary: str, clause: str, equation: str, audit_id: str, math_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str, normative_status: str = "normative") -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: {clause}
        Annex: None
        Equation/Table: {equation}
        Audit ID: {audit_id}
        Normative status: {normative_status}

    Mathematical form:
        {math_form}

    Parameters:
        input_values:
            Type: float, sequence, or mapping depending on the function signature.
            Unit: unit-explicit parameter names are used, e.g. kWh, kWh/m2, m2, W/(m2*K), m2*K/W, h, or dimensionless.
            Meaning: Audited inputs required by the referenced ISO 52016-1 solar-gain equation, table, or procedure.
            Valid range: Areas, U-values, resistances, heat-transfer coefficients, irradiations, and durations are non-negative unless explicitly documented; factors are constrained to 0..1 where applicable.
            Source: explicit user input, Annex A/B data-sheet value, upstream EPB module value, or future solar/shading routines.

    Returns:
        Type: float or dict[str, object]
        Unit: {returns}
        Meaning: Calculated Clause 6.6.8 monthly solar-gain value or structured precheck/table result.

    Assumptions:
        - Inputs are already aggregated for the same zone, month, and heating or cooling mode.
        - Solar irradiation is already provided on the considered element plane by the EPB M1-13 route.
        - Obstacle shading factors and glazing properties are supplied explicitly or by future Annex E/F routines.

    Sign convention:
        - Positive solar gains add heat to the zone.
        - The sky-radiation term is subtracted in Equations (123) and (124); a positive Q_sky therefore reduces the solar gain.

    Unit convention:
        - Monthly gains and sky-radiation heat flow are kWh per month.
        - Solar irradiation is kWh/m2 per month.
        - No implicit conversion from W, Wh, MJ, or seconds is performed.

    Applicability:
        - Applies to the ISO 52016-1 monthly calculation method for one thermal zone and one month.
        - Applies to heating or cooling mode depending on the supplied monthly solar inputs.

    Limitations:
        - {limitations}
        - Does not calculate solar position, irradiance on tilted planes, obstacle shading, glazing g-values, frame fractions, or national choices.
        - Does not apply Annex B defaults silently.

    Raises:
        ValueError: If numerical inputs are outside the accepted range or required mapping fields are missing.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - none_in_v0_12

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


_TABLE_A_B_SOLAR_GAIN_CHOICES: dict[str, object] = {
    "table_a29_solar_absorption_template": {
        "audit_id": "ISO52016_TBL_A_29",
        "status": "implemented_as_data",
        "description": "Normative data-sheet template for differentiating or selecting solar absorption coefficients of opaque external surfaces.",
        "categories": {
            "1_light_colour": {"alpha_sol": 0.3},
            "2_intermediate_colour": {"alpha_sol": 0.6},
            "3_dark_colour": {"alpha_sol": 0.9},
        },
    },
    "table_b29_solar_absorption_defaults": {
        "audit_id": "ISO52016_TBL_B_29",
        "status": "implemented_as_data",
        "differentiation_in_solar_absorption_coefficient": False,
        "default_category": 2,
        "default_alpha_sol": 0.6,
        "categories": {
            "1_light_colour": {"alpha_sol": 0.3, "specification": "not_applicable_in_table_b29_default"},
            "2_intermediate_colour": {"alpha_sol": 0.6, "specification": "not_applicable_in_table_b29_default"},
            "3_dark_colour": {"alpha_sol": 0.9, "specification": "not_applicable_in_table_b29_default"},
        },
    },
    "table_a30_sky_view_factor_template": {
        "audit_id": "ISO52016_TBL_A_30",
        "status": "implemented_as_data",
        "description": "Normative data-sheet template for view factor to sky values.",
    },
    "table_b30_sky_view_factor_defaults": {
        "audit_id": "ISO52016_TBL_B_30",
        "status": "implemented_as_data",
        "unshaded_horizontal_roof": 1.0,
        "unshaded_vertical_wall": 0.5,
    },
    "table_a31_sky_temperature_difference_template": {
        "audit_id": "ISO52016_TBL_A_31",
        "status": "implemented_as_data",
        "description": "Normative data-sheet template for monthly difference between external air temperature and sky temperature by climatic region.",
    },
    "table_b31_sky_temperature_difference_defaults_k": {
        "audit_id": "ISO52016_TBL_B_31",
        "status": "implemented_as_data",
        "sub_polar_areas": 9.0,
        "tropics": 13.0,
        "intermediate_zones": 11.0,
    },
}


def get_monthly_solar_gain_choice_tables() -> dict[str, object]:
    return dict(_TABLE_A_B_SOLAR_GAIN_CHOICES)


get_monthly_solar_gain_choice_tables.__doc__ = _doc(
    "Return implemented Annex A/B metadata relevant to Clause 6.6.8 monthly solar heat gains.",
    "Annex A and Annex B",
    "Tables A.29, A.30, A.31, B.29, B.30, and B.31",
    "ISO52016_TBL_A_29 / ISO52016_TBL_A_30 / ISO52016_TBL_A_31 / ISO52016_TBL_B_29 / ISO52016_TBL_B_30 / ISO52016_TBL_B_31",
    "Data lookup only; no thermal equation is evaluated.",
    "dict with dimensionless and K values",
    "tests/test_monthly_solar_heat_gains.py::test_annex_a_b_solar_gain_choice_tables_are_exposed",
    "The function exposes table metadata and default values but does not select or apply them to a case unless the caller explicitly uses them.",
    "get_monthly_solar_gain_choice_tables()['table_b30_sky_view_factor_defaults']['unshaded_vertical_wall']",
    "0.5",
    "normative/informative table data",
)


def get_table_b29_default_solar_absorption_coefficients() -> dict[str, object]:
    return dict(_TABLE_A_B_SOLAR_GAIN_CHOICES["table_b29_solar_absorption_defaults"])


get_table_b29_default_solar_absorption_coefficients.__doc__ = _doc(
    "Return Table B.29 informative default solar absorption coefficient data.",
    "Annex B",
    "Table B.29",
    "ISO52016_TBL_B_29",
    "Data lookup only; default category 2 gives alpha_sol = 0.6.",
    "dict with dimensionless values",
    "tests/test_monthly_solar_heat_gains.py::test_table_b29_defaults",
    "The returned values are informative defaults and are not applied silently by calculation functions.",
    "get_table_b29_default_solar_absorption_coefficients()['default_alpha_sol']",
    "0.6",
    "informative",
)


def get_table_b30_default_sky_view_factors() -> dict[str, float]:
    data = _TABLE_A_B_SOLAR_GAIN_CHOICES["table_b30_sky_view_factor_defaults"]
    return {"unshaded_horizontal_roof": float(data["unshaded_horizontal_roof"]), "unshaded_vertical_wall": float(data["unshaded_vertical_wall"])}


get_table_b30_default_sky_view_factors.__doc__ = _doc(
    "Return Table B.30 informative default sky-view factors.",
    "Annex B",
    "Table B.30",
    "ISO52016_TBL_B_30",
    "Data lookup only; unshaded horizontal roof = 1.0 and unshaded vertical wall = 0.5.",
    "dict with dimensionless values",
    "tests/test_monthly_solar_heat_gains.py::test_table_b30_defaults",
    "The returned values are informative defaults and are not applied silently by calculation functions.",
    "get_table_b30_default_sky_view_factors()['unshaded_horizontal_roof']",
    "1.0",
    "informative",
)


def get_table_b31_default_sky_temperature_differences_k() -> dict[str, float]:
    data = _TABLE_A_B_SOLAR_GAIN_CHOICES["table_b31_sky_temperature_difference_defaults_k"]
    return {"sub_polar_areas": float(data["sub_polar_areas"]), "tropics": float(data["tropics"]), "intermediate_zones": float(data["intermediate_zones"])}


get_table_b31_default_sky_temperature_differences_k.__doc__ = _doc(
    "Return Table B.31 informative default sky-temperature difference values.",
    "Annex B",
    "Table B.31",
    "ISO52016_TBL_B_31",
    "Data lookup only; sub-polar = 9 K, tropics = 13 K, intermediate zones = 11 K.",
    "dict with K values",
    "tests/test_monthly_solar_heat_gains.py::test_table_b31_defaults",
    "The returned values are informative defaults and are not applied silently by calculation functions.",
    "get_table_b31_default_sky_temperature_differences_k()['intermediate_zones']",
    "11.0",
    "informative",
)


def overall_solar_heat_gains_without_unconditioned_zones_kwh(
    direct_solar_heat_gains_conditioned_zone_kwh: float,
) -> float:
    return _as_float(direct_solar_heat_gains_conditioned_zone_kwh, "direct_solar_heat_gains_conditioned_zone_kwh")


overall_solar_heat_gains_without_unconditioned_zones_kwh.__doc__ = _doc(
    "Return the overall monthly solar heat gains when no adjacent thermally unconditioned zones are present.",
    "6.6.8.1",
    "Equation (120)",
    "ISO52016_EQ_120",
    "Q_sol_ztc_m = Q_sol_dir_ztc_m.",
    "kWh",
    "tests/test_monthly_solar_heat_gains.py::test_overall_solar_gains_equation_120_allows_positive_zero_and_negative",
    "Only the direct solar gains in the thermally conditioned zone are included.",
    "overall_solar_heat_gains_without_unconditioned_zones_kwh(10.0)",
    "10.0",
)


def overall_solar_heat_gains_with_unconditioned_zones_kwh(
    direct_solar_heat_gains_conditioned_zone_kwh: float,
    adjacent_unconditioned_zone_solar_gain_terms: Sequence[Mapping[str, Any]],
) -> float:
    q_total = _as_float(direct_solar_heat_gains_conditioned_zone_kwh, "direct_solar_heat_gains_conditioned_zone_kwh")
    for index, term in enumerate(adjacent_unconditioned_zone_solar_gain_terms):
        if not isinstance(term, Mapping):
            raise ValueError(f"adjacent_unconditioned_zone_solar_gain_terms[{index}] must be a mapping")
        required = [
            "adjustment_factor_unconditioned_zone",
            "distribution_factor",
            "max_gain_reduction_factor",
            "direct_solar_heat_gains_unconditioned_zone_kwh",
        ]
        for key in required:
            if key not in term:
                raise ValueError(f"adjacent_unconditioned_zone_solar_gain_terms[{index}] missing {key}")
        b_ztu = _as_unit_interval_float(term["adjustment_factor_unconditioned_zone"], f"adjacent_unconditioned_zone_solar_gain_terms[{index}].adjustment_factor_unconditioned_zone")
        distribution = _as_unit_interval_float(term["distribution_factor"], f"adjacent_unconditioned_zone_solar_gain_terms[{index}].distribution_factor")
        f_gn_max = _as_unit_interval_float(term["max_gain_reduction_factor"], f"adjacent_unconditioned_zone_solar_gain_terms[{index}].max_gain_reduction_factor")
        q_ztu = _as_float(term["direct_solar_heat_gains_unconditioned_zone_kwh"], f"adjacent_unconditioned_zone_solar_gain_terms[{index}].direct_solar_heat_gains_unconditioned_zone_kwh")
        q_total += (1.0 - b_ztu) * distribution * f_gn_max * q_ztu
    return q_total


overall_solar_heat_gains_with_unconditioned_zones_kwh.__doc__ = _doc(
    "Calculate overall monthly solar heat gains including attributed gains from adjacent thermally unconditioned zones.",
    "6.6.8.1",
    "Equation (121)",
    "ISO52016_EQ_121",
    "Q_sol_ztc_m = Q_sol_dir_ztc_m + sum_k((1 - b_ztu_k_m) * F_ztc_ztu_k_m * f_gn_max_H_ztu_k_m * Q_sol_dir_ztu_k_m).",
    "kWh",
    "tests/test_monthly_solar_heat_gains.py::test_overall_solar_gains_equation_121_unconditioned_terms",
    "Requires upstream values for b_ztu, F_ztc_ztu, and f_gn_max_H; Annex E.3 itself is not implemented in this function.",
    "round(overall_solar_heat_gains_with_unconditioned_zones_kwh(100.0, [{'adjustment_factor_unconditioned_zone': 0.2, 'distribution_factor': 0.5, 'max_gain_reduction_factor': 0.8, 'direct_solar_heat_gains_unconditioned_zone_kwh': 50.0}]), 1)",
    "116.0",
)


def direct_solar_heat_gains_kwh(
    window_solar_heat_gains_kwh: Sequence[float],
    opaque_solar_heat_gains_kwh: Sequence[float],
) -> float:
    if not isinstance(window_solar_heat_gains_kwh, Sequence) or isinstance(window_solar_heat_gains_kwh, (str, bytes)):
        raise ValueError("window_solar_heat_gains_kwh must be a sequence")
    if not isinstance(opaque_solar_heat_gains_kwh, Sequence) or isinstance(opaque_solar_heat_gains_kwh, (str, bytes)):
        raise ValueError("opaque_solar_heat_gains_kwh must be a sequence")
    return sum(_as_float(value, f"window_solar_heat_gains_kwh[{index}]") for index, value in enumerate(window_solar_heat_gains_kwh)) + sum(_as_float(value, f"opaque_solar_heat_gains_kwh[{index}]") for index, value in enumerate(opaque_solar_heat_gains_kwh))


direct_solar_heat_gains_kwh.__doc__ = _doc(
    "Calculate direct monthly solar heat gains in a zone by summing window and opaque-element solar gains.",
    "6.6.8.2",
    "Equation (122)",
    "ISO52016_EQ_122",
    "Q_sol_dir_zt_m = sum(Q_sol_wi_k_m) + sum(Q_sol_op_k_m).",
    "kWh",
    "tests/test_monthly_solar_heat_gains.py::test_direct_solar_heat_gains_equation_122",
    "The function only sums already-calculated element gains; it does not classify elements or derive their input properties.",
    "direct_solar_heat_gains_kwh([10.0, 5.0], [2.0])",
    "17.0",
)


def window_solar_heat_gain_kwh(
    effective_total_solar_energy_transmittance: float,
    window_area_m2: float,
    frame_area_fraction: float,
    external_obstacle_shading_reduction_factor: float,
    solar_irradiation_kwh_m2: float,
    sky_radiation_heat_flow_kwh: float,
) -> float:
    g_gl = _as_unit_interval_float(effective_total_solar_energy_transmittance, "effective_total_solar_energy_transmittance")
    area = _as_non_negative_float(window_area_m2, "window_area_m2")
    frame_fraction = _as_unit_interval_float(frame_area_fraction, "frame_area_fraction")
    shading = _as_unit_interval_float(external_obstacle_shading_reduction_factor, "external_obstacle_shading_reduction_factor")
    irradiation = _as_non_negative_float(solar_irradiation_kwh_m2, "solar_irradiation_kwh_m2")
    q_sky = _as_float(sky_radiation_heat_flow_kwh, "sky_radiation_heat_flow_kwh")
    return g_gl * area * (1.0 - frame_fraction) * shading * irradiation - q_sky


window_solar_heat_gain_kwh.__doc__ = _doc(
    "Calculate monthly solar heat gain through a transparent envelope element.",
    "6.6.8.2",
    "Equation (123)",
    "ISO52016_EQ_123",
    "Q_sol_wi_m = g_gl_wi_HC_m * A_wi * (1 - F_fr_wi) * F_sh_obst_wi_m * H_sol_wi_m - Q_sky_wi_m.",
    "kWh",
    "tests/test_monthly_solar_heat_gains.py::test_window_solar_heat_gain_equation_123_normal_zero_and_sign",
    "Requires effective g-value, frame fraction, obstacle shading factor, solar irradiation, and sky-radiation term as explicit upstream inputs.",
    "round(window_solar_heat_gain_kwh(0.6, 10.0, 0.2, 0.75, 100.0, 5.0), 1)",
    "355.0",
)


def opaque_solar_heat_gain_kwh(
    solar_absorption_coefficient: float,
    external_surface_heat_resistance_m2k_w: float,
    thermal_transmittance_w_m2k: float,
    projected_area_m2: float,
    external_obstacle_shading_reduction_factor: float,
    solar_irradiation_kwh_m2: float,
    sky_radiation_heat_flow_kwh: float,
) -> float:
    alpha = _as_unit_interval_float(solar_absorption_coefficient, "solar_absorption_coefficient")
    rse = _as_non_negative_float(external_surface_heat_resistance_m2k_w, "external_surface_heat_resistance_m2k_w")
    u_value = _as_non_negative_float(thermal_transmittance_w_m2k, "thermal_transmittance_w_m2k")
    area = _as_non_negative_float(projected_area_m2, "projected_area_m2")
    shading = _as_unit_interval_float(external_obstacle_shading_reduction_factor, "external_obstacle_shading_reduction_factor")
    irradiation = _as_non_negative_float(solar_irradiation_kwh_m2, "solar_irradiation_kwh_m2")
    q_sky = _as_float(sky_radiation_heat_flow_kwh, "sky_radiation_heat_flow_kwh")
    return alpha * rse * u_value * area * shading * irradiation - q_sky


opaque_solar_heat_gain_kwh.__doc__ = _doc(
    "Calculate monthly solar heat gain through an opaque envelope element.",
    "6.6.8.2",
    "Equation (124)",
    "ISO52016_EQ_124",
    "Q_sol_op_k_m = alpha_sol_k * R_se_k * U_c_op_k * A_c_k * F_sh_obst_k_m * H_sol_k_m - Q_sky_k_m.",
    "kWh",
    "tests/test_monthly_solar_heat_gains.py::test_opaque_solar_heat_gain_equation_124_normal_zero_and_sign",
    "Requires an explicit or upstream corrected U-value where ventilated layers could otherwise overestimate transmitted solar heat gain.",
    "round(opaque_solar_heat_gain_kwh(0.6, 0.04, 0.2, 50.0, 0.8, 100.0, 1.0), 1)",
    "18.2",
)


def sky_radiation_heat_flow_kwh(
    sky_view_factor: float,
    external_surface_heat_resistance_m2k_w: float,
    thermal_transmittance_w_m2k: float,
    projected_area_m2: float,
    external_longwave_radiative_heat_transfer_coefficient_w_m2k: float,
    sky_air_temperature_difference_k: float,
    duration_h: float,
) -> float:
    f_sky = _as_unit_interval_float(sky_view_factor, "sky_view_factor")
    rse = _as_non_negative_float(external_surface_heat_resistance_m2k_w, "external_surface_heat_resistance_m2k_w")
    u_value = _as_non_negative_float(thermal_transmittance_w_m2k, "thermal_transmittance_w_m2k")
    area = _as_non_negative_float(projected_area_m2, "projected_area_m2")
    h_lr = _as_non_negative_float(external_longwave_radiative_heat_transfer_coefficient_w_m2k, "external_longwave_radiative_heat_transfer_coefficient_w_m2k")
    delta_theta = _as_float(sky_air_temperature_difference_k, "sky_air_temperature_difference_k")
    duration = _as_non_negative_float(duration_h, "duration_h")
    return 0.001 * f_sky * rse * u_value * area * h_lr * delta_theta * duration


sky_radiation_heat_flow_kwh.__doc__ = _doc(
    "Calculate monthly extra heat flow due to thermal radiation to the sky for one envelope element.",
    "6.6.8.3",
    "Equation (125)",
    "ISO52016_EQ_125",
    "Q_sky_k_m = 0.001 * F_sky_k * R_se_k * U_c_k * A_c_k * h_lr_e_k * Delta_theta_sky_m * Delta_t_m.",
    "kWh",
    "tests/test_monthly_solar_heat_gains.py::test_sky_radiation_heat_flow_equation_125_normal_zero_and_sign",
    "The function does not determine F_sky, R_se, U_c, h_lr, or Delta_theta_sky; it only evaluates the monthly formula from explicit inputs.",
    "round(sky_radiation_heat_flow_kwh(0.5, 0.04, 0.2, 50.0, 5.0, 11.0, 744.0), 3)",
    "8.184",
)


def _window_gain_from_mapping(element: Mapping[str, Any]) -> float:
    return window_solar_heat_gain_kwh(
        element["effective_total_solar_energy_transmittance"],
        element["window_area_m2"],
        element["frame_area_fraction"],
        element["external_obstacle_shading_reduction_factor"],
        element["solar_irradiation_kwh_m2"],
        element.get("sky_radiation_heat_flow_kwh", 0.0),
    )


def _opaque_gain_from_mapping(element: Mapping[str, Any]) -> float:
    return opaque_solar_heat_gain_kwh(
        element["solar_absorption_coefficient"],
        element["external_surface_heat_resistance_m2k_w"],
        element["thermal_transmittance_w_m2k"],
        element["projected_area_m2"],
        element["external_obstacle_shading_reduction_factor"],
        element["solar_irradiation_kwh_m2"],
        element.get("sky_radiation_heat_flow_kwh", 0.0),
    )


def summarize_monthly_solar_heat_gains_6_6_8(data: Mapping[str, Any]) -> dict[str, object]:
    if not isinstance(data, Mapping):
        raise ValueError("data must be a mapping")
    zone_id = str(data.get("zone_id", ""))
    if not zone_id:
        raise ValueError("zone_id must be provided")
    window_elements = data.get("window_elements", []) or []
    opaque_elements = data.get("opaque_elements", []) or []
    if not isinstance(window_elements, Sequence) or isinstance(window_elements, (str, bytes)):
        raise ValueError("window_elements must be a sequence")
    if not isinstance(opaque_elements, Sequence) or isinstance(opaque_elements, (str, bytes)):
        raise ValueError("opaque_elements must be a sequence")

    window_gains = []
    for index, element in enumerate(window_elements):
        if not isinstance(element, Mapping):
            raise ValueError(f"window_elements[{index}] must be a mapping")
        window_gains.append(_window_gain_from_mapping(element))
    opaque_gains = []
    for index, element in enumerate(opaque_elements):
        if not isinstance(element, Mapping):
            raise ValueError(f"opaque_elements[{index}] must be a mapping")
        opaque_gains.append(_opaque_gain_from_mapping(element))

    q_dir = direct_solar_heat_gains_kwh(window_gains, opaque_gains)
    adjacent_h = data.get("adjacent_unconditioned_zone_solar_gain_terms_heating", []) or []
    adjacent_c = data.get("adjacent_unconditioned_zone_solar_gain_terms_cooling", []) or []
    q_h = overall_solar_heat_gains_with_unconditioned_zones_kwh(q_dir, adjacent_h) if adjacent_h else overall_solar_heat_gains_without_unconditioned_zones_kwh(q_dir)
    q_c = overall_solar_heat_gains_with_unconditioned_zones_kwh(q_dir, adjacent_c) if adjacent_c else overall_solar_heat_gains_without_unconditioned_zones_kwh(q_dir)

    sky_example_result = None
    sky_example = data.get("sky_radiation_example")
    if isinstance(sky_example, Mapping):
        sky_example_result = sky_radiation_heat_flow_kwh(
            sky_example["sky_view_factor"],
            sky_example["external_surface_heat_resistance_m2k_w"],
            sky_example["thermal_transmittance_w_m2k"],
            sky_example["projected_area_m2"],
            sky_example["external_longwave_radiative_heat_transfer_coefficient_w_m2k"],
            sky_example["sky_air_temperature_difference_k"],
            sky_example["duration_h"],
        )

    return {
        "status": "clause_6_6_8_monthly_solar_heat_gains_precheck_completed",
        "zone_id": zone_id,
        "window_solar_heat_gains_kwh": window_gains,
        "opaque_solar_heat_gains_kwh": opaque_gains,
        "direct_solar_heat_gains_kwh": q_dir,
        "overall_solar_heat_gains_heating_kwh": q_h,
        "overall_solar_heat_gains_cooling_kwh": q_c,
        "adjacent_unconditioned_terms_heating_count": len(adjacent_h),
        "adjacent_unconditioned_terms_cooling_count": len(adjacent_c),
        "sky_radiation_example_kwh": sky_example_result,
    }


summarize_monthly_solar_heat_gains_6_6_8.__doc__ = _doc(
    "Run a structured precheck for Clause 6.6.8 monthly solar heat gains for heating and cooling mode.",
    "6.6.8",
    "Equations (120), (121), (122), (123), (124), and (125)",
    "ISO52016_EQ_120 / ISO52016_EQ_121 / ISO52016_EQ_122 / ISO52016_EQ_123 / ISO52016_EQ_124 / ISO52016_EQ_125",
    "Calculate element gains from Equations (123) and (124), sum with Equation (122), then apply Equation (120) or (121) depending on adjacent unconditioned-zone solar-gain terms.",
    "dict with kWh fields",
    "tests/test_monthly_solar_heat_gains.py::test_summarize_monthly_solar_heat_gains_6_6_8",
    "This wrapper is a precheck, not a complete monthly-model orchestration; upstream Annex E, Annex F, and EPB M1-13 solar routes remain explicit inputs.",
    "summarize_monthly_solar_heat_gains_6_6_8({'zone_id': 'ZT1', 'window_elements': [], 'opaque_elements': []})['direct_solar_heat_gains_kwh']",
    "0",
)
