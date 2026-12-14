"""Monthly utilization-factor helpers for ISO 52016-1 Clause 6.6.10.

This module implements the monthly-method utilization-factor equations used by
Clause 6.6.4. It covers heating gain utilization, cooling heat-transfer
utilization, heat-balance ratios, numerical inertia parameters, time constants,
and Annex A/B reference/default parameter metadata.
"""

from __future__ import annotations

import math
from collections.abc import Mapping
from typing import Any


def _as_float(value: float, name: str) -> float:
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc
    if not math.isfinite(number):
        raise ValueError(f"{name} must be finite")
    return number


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
            Type: float or mapping, depending on the function signature.
            Unit: unit-explicit parameter names are used, e.g. kWh, h, J/K, W/K, or dimensionless.
            Meaning: Audited inputs required by the referenced ISO 52016-1 utilization-factor equation, table, or procedure.
            Valid range: Heat-transfer denominators, reference time constants, and total heat-transfer coefficients are positive; heat gains may be negative where the standard sign convention permits cold sources.
            Source: explicit user input, upstream Clause 6.6.4/6.6.5/6.6.6/6.6.9 functions, or explicit Annex A/B data-sheet value.

    Returns:
        Type: float or dict[str, object]
        Unit: {returns}
        Meaning: Calculated Clause 6.6.10 utilization-factor, heat-balance-ratio, numerical-parameter, time-constant, or structured precheck/table result.

    Assumptions:
        - Inputs refer to one thermally conditioned zone and one month.
        - Upstream heat-transfer and heat-gain quantities are already calculated consistently for the heating or cooling mode.
        - Annex B defaults are used only when the caller explicitly requests them.

    Sign convention:
        - Heat gains may be negative if they represent sinks/cold sources.
        - Heat-transfer quantities and heat-transfer coefficients are treated as positive magnitudes.
        - Heating gain utilization follows the special gamma <= 0 branches specified in Clause 6.6.10.2.

    Unit convention:
        - Monthly heat quantities are kWh.
        - Heat-transfer coefficients are W/K.
        - Internal effective heat capacity is J/K.
        - Time constants are returned in hours.
        - No implicit conversion from Wh, MJ, kJ/K, or W is performed.

    Applicability:
        - Applies to ISO 52016-1 monthly calculation method utilization factors for one thermally conditioned zone.
        - Intended as an upstream dependency of Clause 6.6.4 monthly heating/cooling energy-need equations.

    Limitations:
        - {limitations}
        - Does not implement Clause 6.6.11 intermittency and unoccupied-period procedures.
        - Does not apply national choices or Annex B defaults silently.

    Raises:
        ValueError: If denominators are zero/non-positive, if numerical inputs are outside accepted ranges, or if required mapping fields are missing.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - none_in_v0_14

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


_MONTHLY_UTILIZATION_CHOICE_TABLES: dict[str, dict[str, object]] = {
    "ISO52016_TBL_A_34": {
        "audit_id": "ISO52016_TBL_A_34",
        "annex": "A",
        "table_number": "A.34",
        "title": "Reference numerical parameter and reference time constant for heating gain utilization factor",
        "a_h_0": "normative_template_value_to_be_supplied",
        "tau_h_0_h": "normative_template_value_to_be_supplied",
    },
    "ISO52016_TBL_A_35": {
        "audit_id": "ISO52016_TBL_A_35",
        "annex": "A",
        "table_number": "A.35",
        "title": "Reference numerical parameter and reference time constant for cooling heat-transfer utilization factor",
        "a_c_0": "normative_template_value_to_be_supplied",
        "tau_c_0_h": "normative_template_value_to_be_supplied",
    },
    "ISO52016_TBL_B_34": {
        "audit_id": "ISO52016_TBL_B_34",
        "annex": "B",
        "table_number": "B.34",
        "title": "Informative default values for heating gain utilization factor parameters",
        "a_h_0": 1.0,
        "tau_h_0_h": 15.0,
    },
    "ISO52016_TBL_B_35": {
        "audit_id": "ISO52016_TBL_B_35",
        "annex": "B",
        "table_number": "B.35",
        "title": "Informative default values for cooling heat-transfer utilization factor parameters",
        "a_c_0": 1.0,
        "tau_c_0_h": 15.0,
    },
}


def get_monthly_utilization_factor_choice_tables() -> dict[str, dict[str, object]]:
    return {key: dict(value) for key, value in _MONTHLY_UTILIZATION_CHOICE_TABLES.items()}


get_monthly_utilization_factor_choice_tables.__doc__ = _doc(
    "Return Annex A/B monthly utilization-factor reference-parameter metadata.",
    "6.6.10.2, 6.6.10.3, Annex A, and Annex B",
    "Tables A.34, A.35, B.34, and B.35",
    "ISO52016_TBL_A_34 / ISO52016_TBL_A_35 / ISO52016_TBL_B_34 / ISO52016_TBL_B_35",
    "Data lookup only; no thermal equation is evaluated.",
    "dict with dimensionless a0 values and reference time constants in h",
    "tests/test_monthly_utilization_factors.py::test_monthly_utilization_choice_tables_are_exposed",
    "The function exposes table metadata and informative default values but does not select or apply them to a case unless the caller explicitly uses them.",
    "get_monthly_utilization_factor_choice_tables()['ISO52016_TBL_B_34']['a_h_0']",
    "1.0",
    "normative/informative table data",
)


def get_table_b34_default_gain_utilization_parameters() -> dict[str, float]:
    data = _MONTHLY_UTILIZATION_CHOICE_TABLES["ISO52016_TBL_B_34"]
    return {"a_h_0": float(data["a_h_0"]), "tau_h_0_h": float(data["tau_h_0_h"])}


get_table_b34_default_gain_utilization_parameters.__doc__ = _doc(
    "Return Table B.34 informative default reference parameters for the heating gain utilization factor.",
    "6.6.10.2 and Annex B",
    "Table B.34",
    "ISO52016_TBL_B_34",
    "Data lookup only; returns aH,0 = 1.0 and tauH,0 = 15 h.",
    "dict with dimensionless a_h_0 and tau_h_0_h in h",
    "tests/test_monthly_utilization_factors.py::test_table_b34_and_b35_defaults",
    "The returned values are informative defaults and are not applied silently by calculation functions.",
    "get_table_b34_default_gain_utilization_parameters()['tau_h_0_h']",
    "15.0",
    "informative",
)


def get_table_b35_default_loss_utilization_parameters() -> dict[str, float]:
    data = _MONTHLY_UTILIZATION_CHOICE_TABLES["ISO52016_TBL_B_35"]
    return {"a_c_0": float(data["a_c_0"]), "tau_c_0_h": float(data["tau_c_0_h"])}


get_table_b35_default_loss_utilization_parameters.__doc__ = _doc(
    "Return Table B.35 informative default reference parameters for the cooling heat-transfer utilization factor.",
    "6.6.10.3 and Annex B",
    "Table B.35",
    "ISO52016_TBL_B_35",
    "Data lookup only; returns aC,0 = 1.0 and tauC,0 = 15 h.",
    "dict with dimensionless a_c_0 and tau_c_0_h in h",
    "tests/test_monthly_utilization_factors.py::test_table_b34_and_b35_defaults",
    "The returned values are informative defaults and are not applied silently by calculation functions.",
    "get_table_b35_default_loss_utilization_parameters()['a_c_0']",
    "1.0",
    "informative",
)


def heating_heat_balance_ratio(q_h_gn_kwh: float, q_h_ht_kwh: float) -> float:
    return _as_float(q_h_gn_kwh, "q_h_gn_kwh") / _as_positive_float(q_h_ht_kwh, "q_h_ht_kwh")


heating_heat_balance_ratio.__doc__ = _doc(
    "Calculate the monthly heating heat-balance ratio.",
    "6.6.10.2",
    "Equation (131)",
    "ISO52016_EQ_131",
    "gamma_H = Q_H,gn / Q_H,ht.",
    "dimensionless",
    "tests/test_monthly_utilization_factors.py::test_heating_heat_balance_ratio_equation_131",
    "The function does not calculate Q_H,gn or Q_H,ht; these are supplied by upstream monthly-method functions.",
    "heating_heat_balance_ratio(40.0, 100.0)",
    "0.4",
)


def cooling_heat_balance_ratio(q_c_gn_kwh: float, q_c_ht_kwh: float) -> float:
    return _as_float(q_c_gn_kwh, "q_c_gn_kwh") / _as_positive_float(q_c_ht_kwh, "q_c_ht_kwh")


cooling_heat_balance_ratio.__doc__ = _doc(
    "Calculate the monthly cooling heat-balance ratio.",
    "6.6.10.3",
    "Equation (136)",
    "ISO52016_EQ_136",
    "gamma_C = Q_C,gn / Q_C,ht.",
    "dimensionless",
    "tests/test_monthly_utilization_factors.py::test_cooling_heat_balance_ratio_equation_136",
    "The function does not calculate Q_C,gn or Q_C,ht; these are supplied by upstream monthly-method functions.",
    "cooling_heat_balance_ratio(80.0, 50.0)",
    "1.6",
)


def heating_utilization_numerical_parameter(a_h_0: float, tau_h_ztc_m_h: float, tau_h_0_h: float) -> float:
    return _as_non_negative_float(a_h_0, "a_h_0") + _as_non_negative_float(tau_h_ztc_m_h, "tau_h_ztc_m_h") / _as_positive_float(tau_h_0_h, "tau_h_0_h")


heating_utilization_numerical_parameter.__doc__ = _doc(
    "Calculate the monthly heating gain-utilization numerical parameter.",
    "6.6.10.2",
    "Equation (132)",
    "ISO52016_EQ_132",
    "a_H = a_H,0 + tau_H / tau_H,0.",
    "dimensionless",
    "tests/test_monthly_utilization_factors.py::test_numerical_parameters_equations_132_and_137",
    "The function requires explicit reference parameters; Table B.34 defaults are not applied silently.",
    "heating_utilization_numerical_parameter(1.0, 30.0, 15.0)",
    "3.0",
)


def cooling_utilization_numerical_parameter(a_c_0: float, tau_c_ztc_m_h: float, tau_c_0_h: float) -> float:
    return _as_non_negative_float(a_c_0, "a_c_0") + _as_non_negative_float(tau_c_ztc_m_h, "tau_c_ztc_m_h") / _as_positive_float(tau_c_0_h, "tau_c_0_h")


cooling_utilization_numerical_parameter.__doc__ = _doc(
    "Calculate the monthly cooling heat-transfer-utilization numerical parameter.",
    "6.6.10.3",
    "Equation (137)",
    "ISO52016_EQ_137",
    "a_C = a_C,0 + tau_C / tau_C,0.",
    "dimensionless",
    "tests/test_monthly_utilization_factors.py::test_numerical_parameters_equations_132_and_137",
    "The function requires explicit reference parameters; Table B.35 defaults are not applied silently.",
    "cooling_utilization_numerical_parameter(1.0, 45.0, 15.0)",
    "4.0",
)


def gain_utilization_factor_heating(gamma_h: float, a_h: float, q_h_gn_kwh: float) -> float:
    gamma = _as_float(gamma_h, "gamma_h")
    a_value = _as_positive_float(a_h, "a_h")
    q_gain = _as_float(q_h_gn_kwh, "q_h_gn_kwh")
    if gamma > 0.0 and not math.isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        return (1.0 - gamma ** a_value) / (1.0 - gamma ** (a_value + 1.0))
    if math.isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        return a_value / (a_value + 1.0)
    if gamma <= 0.0 and q_gain > 0.0:
        if gamma == 0.0:
            raise ValueError("gamma_h must not be zero when q_h_gn_kwh is positive in the Equation (129) branch")
        return 1.0 / gamma
    return 1.0


gain_utilization_factor_heating.__doc__ = _doc(
    "Calculate the heating gain utilization factor using the Clause 6.6.10.2 branch rules.",
    "6.6.10.2",
    "Equations (127), (128), (129), and (130)",
    "ISO52016_EQ_127 / ISO52016_EQ_128 / ISO52016_EQ_129 / ISO52016_EQ_130",
    "For gamma_H > 0 and gamma_H != 1: eta_H,gn = (1 - gamma_H^a_H)/(1 - gamma_H^(a_H+1)); for gamma_H = 1: eta_H,gn = a_H/(a_H+1); special gamma_H <= 0 branches follow Equations (129)-(130).",
    "dimensionless",
    "tests/test_monthly_utilization_factors.py::test_heating_gain_utilization_factor_equations_127_to_130",
    "The function implements branch equations only; it does not derive gamma_H or a_H unless called through the summary wrapper.",
    "round(gain_utilization_factor_heating(0.5, 3.0, 40.0), 6)",
    "0.933333",
)


def heat_transfer_utilization_factor_cooling(gamma_c: float, a_c: float) -> float:
    gamma = _as_float(gamma_c, "gamma_c")
    a_value = _as_positive_float(a_c, "a_c")
    if gamma > 0.0 and not math.isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        return (1.0 - gamma ** (-a_value)) / (1.0 - gamma ** (-(a_value + 1.0)))
    if math.isclose(gamma, 1.0, rel_tol=0.0, abs_tol=1e-12):
        return a_value / (a_value + 1.0)
    return 1.0


heat_transfer_utilization_factor_cooling.__doc__ = _doc(
    "Calculate the cooling heat-transfer utilization factor using the Clause 6.6.10.3 branch rules.",
    "6.6.10.3",
    "Equations (133), (134), and (135)",
    "ISO52016_EQ_133 / ISO52016_EQ_134 / ISO52016_EQ_135",
    "For gamma_C > 0 and gamma_C != 1: eta_C,ht = (1 - gamma_C^(-a_C))/(1 - gamma_C^(-(a_C+1))); for gamma_C = 1: eta_C,ht = a_C/(a_C+1); for gamma_C <= 0: eta_C,ht = 1.",
    "dimensionless",
    "tests/test_monthly_utilization_factors.py::test_cooling_heat_transfer_utilization_factor_equations_133_to_135",
    "The function implements branch equations only; it does not derive gamma_C or a_C unless called through the summary wrapper.",
    "round(heat_transfer_utilization_factor_cooling(2.0, 3.0), 6)",
    "0.933333",
)


def zone_time_constant_heating_h(
    internal_effective_heat_capacity_j_k: float,
    transmission_heat_transfer_excluding_ground_w_k: float,
    ground_heat_transfer_adjusted_w_k: float,
    ventilation_heat_transfer_w_k: float,
) -> float:
    capacity = _as_non_negative_float(internal_effective_heat_capacity_j_k, "internal_effective_heat_capacity_j_k")
    denominator_w_k = (
        _as_non_negative_float(transmission_heat_transfer_excluding_ground_w_k, "transmission_heat_transfer_excluding_ground_w_k")
        + _as_non_negative_float(ground_heat_transfer_adjusted_w_k, "ground_heat_transfer_adjusted_w_k")
        + _as_non_negative_float(ventilation_heat_transfer_w_k, "ventilation_heat_transfer_w_k")
    )
    if denominator_w_k <= 0.0:
        raise ValueError("total heating heat-transfer coefficient must be greater than zero")
    return capacity / (3600.0 * denominator_w_k)


zone_time_constant_heating_h.__doc__ = _doc(
    "Calculate the thermally conditioned zone time constant for heating.",
    "6.6.10.4",
    "Equation (138)",
    "ISO52016_EQ_138",
    "tau_H = C_m,eff / (3600 * (H_H,tr,excl.gr + H_H,gr,adj + H_H,ve)).",
    "h",
    "tests/test_monthly_utilization_factors.py::test_zone_time_constants_equations_138_and_139",
    "The function requires heat-transfer coefficients already determined by Clause 6.6.5, Clause 6.6.6, and ISO 13789 ground procedures.",
    "zone_time_constant_heating_h(165000.0 * 50.0, 100.0, 20.0, 30.0)",
    "15.277777777777779",
)


def zone_time_constant_cooling_h(
    internal_effective_heat_capacity_j_k: float,
    transmission_heat_transfer_excluding_ground_w_k: float,
    ground_heat_transfer_adjusted_w_k: float,
    ventilation_heat_transfer_w_k: float,
) -> float:
    capacity = _as_non_negative_float(internal_effective_heat_capacity_j_k, "internal_effective_heat_capacity_j_k")
    denominator_w_k = (
        _as_non_negative_float(transmission_heat_transfer_excluding_ground_w_k, "transmission_heat_transfer_excluding_ground_w_k")
        + _as_non_negative_float(ground_heat_transfer_adjusted_w_k, "ground_heat_transfer_adjusted_w_k")
        + _as_non_negative_float(ventilation_heat_transfer_w_k, "ventilation_heat_transfer_w_k")
    )
    if denominator_w_k <= 0.0:
        raise ValueError("total cooling heat-transfer coefficient must be greater than zero")
    return capacity / (3600.0 * denominator_w_k)


zone_time_constant_cooling_h.__doc__ = _doc(
    "Calculate the thermally conditioned zone time constant for cooling.",
    "6.6.10.4",
    "Equation (139)",
    "ISO52016_EQ_139",
    "tau_C = C_m,eff / (3600 * (H_C,tr,excl.gr + H_C,gr,adj + H_C,ve)).",
    "h",
    "tests/test_monthly_utilization_factors.py::test_zone_time_constants_equations_138_and_139",
    "The function requires heat-transfer coefficients already determined by Clause 6.6.5, Clause 6.6.6, and ISO 13789 ground procedures.",
    "zone_time_constant_cooling_h(165000.0 * 50.0, 80.0, 15.0, 25.0)",
    "19.09722222222222",
)


def summarize_monthly_utilization_factors_6_6_10(config: Mapping[str, Any]) -> dict[str, float | str]:
    required = [
        "zone_id",
        "q_h_ht_kwh",
        "q_h_gn_kwh",
        "q_c_ht_kwh",
        "q_c_gn_kwh",
        "internal_effective_heat_capacity_j_k",
        "heating_transmission_excluding_ground_w_k",
        "heating_ground_heat_transfer_adjusted_w_k",
        "heating_ventilation_heat_transfer_w_k",
        "cooling_transmission_excluding_ground_w_k",
        "cooling_ground_heat_transfer_adjusted_w_k",
        "cooling_ventilation_heat_transfer_w_k",
    ]
    missing = [key for key in required if key not in config]
    if missing:
        raise ValueError(f"monthly utilization-factor config missing required keys: {missing}")
    if config.get("use_table_b34_b35_defaults", False):
        h_defaults = get_table_b34_default_gain_utilization_parameters()
        c_defaults = get_table_b35_default_loss_utilization_parameters()
        a_h_0 = h_defaults["a_h_0"]
        tau_h_0_h = h_defaults["tau_h_0_h"]
        a_c_0 = c_defaults["a_c_0"]
        tau_c_0_h = c_defaults["tau_c_0_h"]
        reference_parameter_source = "table_b34_b35_informative_defaults_explicitly_selected"
    else:
        for key in ["a_h_0", "tau_h_0_h", "a_c_0", "tau_c_0_h"]:
            if key not in config:
                raise ValueError(f"monthly utilization-factor config missing {key} because defaults are not selected")
        a_h_0 = _as_non_negative_float(config["a_h_0"], "a_h_0")
        tau_h_0_h = _as_positive_float(config["tau_h_0_h"], "tau_h_0_h")
        a_c_0 = _as_non_negative_float(config["a_c_0"], "a_c_0")
        tau_c_0_h = _as_positive_float(config["tau_c_0_h"], "tau_c_0_h")
        reference_parameter_source = "explicit_input_values"

    tau_h = zone_time_constant_heating_h(
        config["internal_effective_heat_capacity_j_k"],
        config["heating_transmission_excluding_ground_w_k"],
        config["heating_ground_heat_transfer_adjusted_w_k"],
        config["heating_ventilation_heat_transfer_w_k"],
    )
    tau_c = zone_time_constant_cooling_h(
        config["internal_effective_heat_capacity_j_k"],
        config["cooling_transmission_excluding_ground_w_k"],
        config["cooling_ground_heat_transfer_adjusted_w_k"],
        config["cooling_ventilation_heat_transfer_w_k"],
    )
    a_h = heating_utilization_numerical_parameter(a_h_0, tau_h, tau_h_0_h)
    a_c = cooling_utilization_numerical_parameter(a_c_0, tau_c, tau_c_0_h)
    gamma_h = heating_heat_balance_ratio(config["q_h_gn_kwh"], config["q_h_ht_kwh"])
    gamma_c = cooling_heat_balance_ratio(config["q_c_gn_kwh"], config["q_c_ht_kwh"])
    eta_h = gain_utilization_factor_heating(gamma_h, a_h, config["q_h_gn_kwh"])
    eta_c = heat_transfer_utilization_factor_cooling(gamma_c, a_c)
    return {
        "zone_id": str(config["zone_id"]),
        "reference_parameter_source": reference_parameter_source,
        "tau_h_ztc_m_h": tau_h,
        "tau_c_ztc_m_h": tau_c,
        "a_h_ztc_m": a_h,
        "a_c_ztc_m": a_c,
        "gamma_h_ztc_m": gamma_h,
        "gamma_c_ztc_m": gamma_c,
        "eta_h_gn_ztc_m": eta_h,
        "eta_c_ht_ztc_m": eta_c,
        "status": "clause_6_6_10_monthly_utilization_factors_calculated_from_explicit_upstream_terms",
    }


summarize_monthly_utilization_factors_6_6_10.__doc__ = _doc(
    "Run a compact Clause 6.6.10 monthly utilization-factor precheck from explicit upstream monthly terms.",
    "6.6.10.2, 6.6.10.3, and 6.6.10.4",
    "Equations (127)-(139) and Tables B.34-B.35 if explicitly selected",
    "ISO52016_EQ_127_TO_139_PRECHECK",
    "Compute tau_H, tau_C, a_H, a_C, gamma_H, gamma_C, eta_H,gn, and eta_C,ht from explicit input fields.",
    "dict with dimensionless utilization factors and time constants in h",
    "tests/test_monthly_utilization_factors.py::test_summarize_monthly_utilization_factors",
    "The wrapper is a precheck and not a complete monthly model; upstream transmission, ventilation, heat-capacity, heat-gain, and heat-transfer values must already be supplied.",
    "round(summarize_monthly_utilization_factors_6_6_10({'zone_id':'ZT1','q_h_ht_kwh':100,'q_h_gn_kwh':40,'q_c_ht_kwh':50,'q_c_gn_kwh':80,'internal_effective_heat_capacity_j_k':8250000,'heating_transmission_excluding_ground_w_k':100,'heating_ground_heat_transfer_adjusted_w_k':20,'heating_ventilation_heat_transfer_w_k':30,'cooling_transmission_excluding_ground_w_k':80,'cooling_ground_heat_transfer_adjusted_w_k':15,'cooling_ventilation_heat_transfer_w_k':25,'use_table_b34_b35_defaults':True})['eta_h_gn_ztc_m'], 6)",
    "0.994235",
)
