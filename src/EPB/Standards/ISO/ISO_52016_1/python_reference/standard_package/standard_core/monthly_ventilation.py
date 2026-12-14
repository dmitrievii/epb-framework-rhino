"""Monthly ventilation heat-transfer helpers for ISO 52016-1 Clause 6.6.6.

The functions in this module calculate the monthly ventilation terms needed
by the Clause 6.6.4 monthly energy-need block. They implement Method A from
Clause 6.6.6.2 and expose Method B only as an external-reference limitation.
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


def _as_positive_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _as_unit_interval_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _doc(summary: str, clause: str, equation: str, audit_id: str, math_form: str, returns: str, tests: str, limitations: str) -> str:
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
        Normative status: normative

    Mathematical form:
        {math_form}

    Parameters:
        input_values:
            Type: float, sequence, or mapping depending on the function signature.
            Unit: unit-explicit parameter names are used, e.g. W/K, °C, h, kg/m3, J/(kg*K), m3/s, or dimensionless.
            Meaning: Audited inputs required by the referenced ISO 52016-1 equation.
            Valid range: Heat-transfer coefficients, densities, heat capacities, durations, and air-flow rates are non-negative or positive where physically required; factors are dimensionless.
            Source: explicit user input, implemented Table 20 constants, Table B.28 default only when explicitly requested, or upstream EPB module input.

    Returns:
        Type: float or dict[str, object]
        Unit: {returns}
        Meaning: Calculated Clause 6.6.6 ventilation value or structured precheck result.

    Assumptions:
        - Inputs are already aggregated for the same thermal zone, month, and heating or cooling mode.
        - Method A is implemented for the monthly ventilation heat-transfer coefficient.
        - Method B is not calculated because it refers to external standards/routes.

    Sign convention:
        - Positive heat transfer is from inside to outside.
        - Heat transfer may be negative if the monthly external or supply condition adds heat to the zone.

    Unit convention:
        - W/K multiplied by K and h is converted to kWh with an explicit 0.001 factor where the result is reported as kWh.
        - Air-flow rates are m3/s and rho*c is J/(m3*K), producing W/K for Equation (114).
        - No implicit conversion from m3/h, Wh, MJ, or seconds is performed.

    Applicability:
        - Applies to the ISO 52016-1 monthly calculation method for one thermally conditioned zone and one month.
        - Applies to heating or cooling mode depending on the supplied calculation temperature and ventilation inputs.

    Limitations:
        - {limitations}
        - Does not calculate air-flow rates from ventilation-system standards under EPB module M5-5.
        - Does not calculate supply-air temperatures from EPB module M5-6.

    Raises:
        ValueError: If numerical inputs are outside the accepted range or required mapping fields are missing.
        NotImplementedError: If the caller requests Method B calculation in the summary wrapper.

    Examples:
        >>> round(monthly_ventilation_heat_transfer_kwh(10.0, 20.0, 5.0, 744.0), 3)
        111.6

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - none_in_v0_10

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def monthly_ventilation_heat_transfer_kwh(
    ventilation_heat_transfer_coefficient_w_k: float,
    calculation_temperature_c: float,
    monthly_external_air_temperature_c: float,
    duration_h: float,
) -> float:
    h_ve = _as_non_negative_float(ventilation_heat_transfer_coefficient_w_k, "ventilation_heat_transfer_coefficient_w_k")
    theta_i = _as_float(calculation_temperature_c, "calculation_temperature_c")
    theta_e = _as_float(monthly_external_air_temperature_c, "monthly_external_air_temperature_c")
    hours = _as_positive_float(duration_h, "duration_h")
    return h_ve * (theta_i - theta_e) * hours * 0.001


monthly_ventilation_heat_transfer_kwh.__doc__ = _doc(
    "Calculate monthly heat transfer by ventilation for heating or cooling mode.",
    "6.6.6.1",
    "Equation (113)",
    "ISO52016_EQ_113",
    "Q_H/C_ve = H_H/C_ve * (theta_int_calc_H/C - theta_e_a_m) * Delta_t_m, with explicit W*h to kWh conversion.",
    "kWh",
    "tests/test_monthly_ventilation.py::test_monthly_ventilation_heat_transfer_equation_113_normal_boundary_and_sign",
    "The printed equation states kWh output while using W/K and hours; this implementation uses an explicit 0.001 W*h-to-kWh conversion to keep the stated units consistent.",
)


def ventilation_heat_transfer_coefficient_method_a_w_k(
    airflow_elements: Sequence[Mapping[str, Any]],
    air_density_kg_m3: float = 1.204,
    specific_heat_air_j_kgk: float = 1006.0,
) -> float:
    rho = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    c_air = _as_positive_float(specific_heat_air_j_kgk, "specific_heat_air_j_kgk")
    total = 0.0
    for index, element in enumerate(airflow_elements):
        if not isinstance(element, Mapping):
            raise ValueError(f"airflow_elements[{index}] must be a mapping")
        if "airflow_rate_m3_s" not in element:
            raise ValueError(f"airflow_elements[{index}] missing airflow_rate_m3_s")
        if "temperature_adjustment_factor" not in element:
            raise ValueError(f"airflow_elements[{index}] missing temperature_adjustment_factor")
        if "dynamics_correction_factor" not in element:
            raise ValueError(f"airflow_elements[{index}] missing dynamics_correction_factor")
        qv = _as_non_negative_float(element["airflow_rate_m3_s"], f"airflow_elements[{index}].airflow_rate_m3_s")
        bve = _as_float(element["temperature_adjustment_factor"], f"airflow_elements[{index}].temperature_adjustment_factor")
        fdyn = _as_non_negative_float(element["dynamics_correction_factor"], f"airflow_elements[{index}].dynamics_correction_factor")
        total += bve * qv * fdyn
    return rho * c_air * total


ventilation_heat_transfer_coefficient_method_a_w_k.__doc__ = _doc(
    "Calculate the monthly overall ventilation heat-transfer coefficient using Method A.",
    "6.6.6.2",
    "Equation (114)",
    "ISO52016_EQ_114",
    "H_H/C_ve = rho_a * c_a * sum_k(b_ve,k,H/C,m * q_V,k,H/C,m * f_ve,dyn,k,m).",
    "W/K",
    "tests/test_monthly_ventilation.py::test_ventilation_heat_transfer_coefficient_method_a_equation_114",
    "Air-flow rates, temperature adjustment factors, and dynamics correction factors must be supplied explicitly or resolved by the summary wrapper from explicit supply-temperature/default-choice inputs.",
)


def temperature_adjustment_factor_ventilation(
    calculation_temperature_c: float,
    supply_temperature_c: float,
    monthly_external_air_temperature_c: float,
) -> float:
    theta_calc = _as_float(calculation_temperature_c, "calculation_temperature_c")
    theta_sup = _as_float(supply_temperature_c, "supply_temperature_c")
    theta_e = _as_float(monthly_external_air_temperature_c, "monthly_external_air_temperature_c")
    denominator = theta_calc - theta_e
    if denominator == 0.0:
        raise ValueError("temperature adjustment factor is undefined when calculation_temperature_c equals monthly_external_air_temperature_c")
    return (theta_calc - theta_sup) / denominator


temperature_adjustment_factor_ventilation.__doc__ = _doc(
    "Calculate the monthly ventilation temperature adjustment factor for one air-flow element.",
    "6.6.6.2",
    "Equation (115)",
    "ISO52016_EQ_115",
    "b_ve,k,H/C,m = (theta_calc,H/C,m - theta_sup,k,H/C,m) / (theta_calc,H/C,m - theta_e,a,m).",
    "dimensionless",
    "tests/test_monthly_ventilation.py::test_temperature_adjustment_factor_equation_115",
    "The denominator-zero case is undefined and is rejected instead of silently returning zero or one.",
)


def temperature_adjustment_factor_unconditioned_zone_ventilation(adjustment_factor_unconditioned_zone: float) -> float:
    return _as_unit_interval_float(adjustment_factor_unconditioned_zone, "adjustment_factor_unconditioned_zone")


temperature_adjustment_factor_unconditioned_zone_ventilation.__doc__ = _doc(
    "Return the ventilation temperature adjustment factor for air supplied from a thermally unconditioned zone.",
    "6.6.6.2",
    "Equation (116)",
    "ISO52016_EQ_116",
    "b_ve,k,H/C,m = b_ztu,m.",
    "dimensionless",
    "tests/test_monthly_ventilation.py::test_unconditioned_zone_temperature_adjustment_factor_equation_116",
    "The adjustment factor b_ztu,m must already be determined by Clause 6.4.5.4; this function does not recalculate it.",
)


def _resolve_airflow_elements(
    raw_elements: Sequence[Mapping[str, Any]],
    calculation_temperature_c: float,
    monthly_external_air_temperature_c: float,
    use_table_b28_default_dynamics_factor: bool,
    table_b28_default_dynamics_factor: float,
) -> list[dict[str, float]]:
    resolved: list[dict[str, float]] = []
    for index, element in enumerate(raw_elements):
        if not isinstance(element, Mapping):
            raise ValueError(f"airflow_elements[{index}] must be a mapping")
        if "airflow_rate_m3_s" not in element:
            raise ValueError(f"airflow_elements[{index}] missing airflow_rate_m3_s")
        qv = _as_non_negative_float(element["airflow_rate_m3_s"], f"airflow_elements[{index}].airflow_rate_m3_s")
        if "temperature_adjustment_factor" in element:
            bve = _as_float(element["temperature_adjustment_factor"], f"airflow_elements[{index}].temperature_adjustment_factor")
        elif "adjustment_factor_unconditioned_zone" in element:
            bve = temperature_adjustment_factor_unconditioned_zone_ventilation(element["adjustment_factor_unconditioned_zone"])
        elif "supply_temperature_c" in element:
            bve = temperature_adjustment_factor_ventilation(
                calculation_temperature_c,
                element["supply_temperature_c"],
                monthly_external_air_temperature_c,
            )
        else:
            raise ValueError(f"airflow_elements[{index}] needs temperature_adjustment_factor, adjustment_factor_unconditioned_zone, or supply_temperature_c")
        if "dynamics_correction_factor" in element:
            fdyn = _as_non_negative_float(element["dynamics_correction_factor"], f"airflow_elements[{index}].dynamics_correction_factor")
        elif use_table_b28_default_dynamics_factor:
            fdyn = table_b28_default_dynamics_factor
        else:
            raise ValueError(f"airflow_elements[{index}] missing dynamics_correction_factor and Table B.28 default was not explicitly requested")
        resolved.append({
            "airflow_rate_m3_s": qv,
            "temperature_adjustment_factor": bve,
            "dynamics_correction_factor": fdyn,
        })
    return resolved


def summarize_monthly_ventilation_heat_transfer_6_6_6(data: Mapping[str, Any]) -> dict[str, object]:
    method = str(data.get("method", "method_a")).lower()
    if method in {"method_b", "both_methods"}:
        raise NotImplementedError("Clause 6.6.6 Method B is an external-reference route and is not implemented in v0.10")
    if method != "method_a":
        raise ValueError("monthly ventilation method must be method_a, method_b, or both_methods")
    zone_id = str(data.get("zone_id", ""))
    if not zone_id:
        raise ValueError("zone_id is required")
    rho = _as_positive_float(data.get("air_density_kg_m3", 1.204), "air_density_kg_m3")
    c_air = _as_positive_float(data.get("specific_heat_air_j_kgk", 1006.0), "specific_heat_air_j_kgk")
    theta_h = _as_float(data["calculation_temperature_heating_c"], "calculation_temperature_heating_c")
    theta_c = _as_float(data["calculation_temperature_cooling_c"], "calculation_temperature_cooling_c")
    theta_e = _as_float(data["monthly_external_air_temperature_c"], "monthly_external_air_temperature_c")
    duration_h = _as_positive_float(data["duration_h"], "duration_h")
    use_default_fdyn = bool(data.get("use_table_b28_default_dynamics_factor", False))
    default_fdyn = _as_non_negative_float(data.get("table_b28_default_dynamics_factor", 1.0), "table_b28_default_dynamics_factor")
    heating_raw = data.get("heating_airflow_elements")
    cooling_raw = data.get("cooling_airflow_elements")
    if not isinstance(heating_raw, Sequence) or isinstance(heating_raw, (str, bytes)):
        raise ValueError("heating_airflow_elements must be a sequence")
    if not isinstance(cooling_raw, Sequence) or isinstance(cooling_raw, (str, bytes)):
        raise ValueError("cooling_airflow_elements must be a sequence")
    heating_elements = _resolve_airflow_elements(heating_raw, theta_h, theta_e, use_default_fdyn, default_fdyn)
    cooling_elements = _resolve_airflow_elements(cooling_raw, theta_c, theta_e, use_default_fdyn, default_fdyn)
    h_h = ventilation_heat_transfer_coefficient_method_a_w_k(heating_elements, rho, c_air)
    h_c = ventilation_heat_transfer_coefficient_method_a_w_k(cooling_elements, rho, c_air)
    q_h = monthly_ventilation_heat_transfer_kwh(h_h, theta_h, theta_e, duration_h)
    q_c = monthly_ventilation_heat_transfer_kwh(h_c, theta_c, theta_e, duration_h)
    return {
        "status": "clause_6_6_6_monthly_ventilation_heat_transfer_method_a_precheck_completed",
        "audit_ids": ["ISO52016_EQ_113", "ISO52016_EQ_114", "ISO52016_EQ_115", "ISO52016_EQ_116"],
        "zone_id": zone_id,
        "method": "method_a",
        "heating_airflow_elements_resolved": heating_elements,
        "cooling_airflow_elements_resolved": cooling_elements,
        "heating_ventilation_heat_transfer_coefficient_w_k": h_h,
        "cooling_ventilation_heat_transfer_coefficient_w_k": h_c,
        "heating_ventilation_heat_transfer_kwh": q_h,
        "cooling_ventilation_heat_transfer_kwh": q_c,
        "unit_note": "Equation (113) output is reported in kWh; implementation uses an explicit 0.001 W*h-to-kWh conversion.",
        "limitations": [
            "Method B is classified as external_reference_required and not implemented.",
            "Air-flow rates and supply temperatures are explicit inputs or upstream results, not calculated here.",
        ],
    }


summarize_monthly_ventilation_heat_transfer_6_6_6.__doc__ = _doc(
    "Run a structured Clause 6.6.6 monthly ventilation precheck for heating and cooling mode.",
    "6.6.6",
    "Equations (113)-(116)",
    "ISO52016_PROC_666_SUMMARY",
    "Resolve airflow-element factors, calculate Method A coefficients, then calculate monthly ventilation heat-transfer terms.",
    "dict with W/K and kWh fields",
    "tests/test_monthly_ventilation.py::test_summarize_monthly_ventilation_6_6_6_precheck",
    "This is a precheck helper, not a full monthly heating/cooling model; it does not update Clause 6.6.4 automatically unless the runner consumes the returned values.",
)
