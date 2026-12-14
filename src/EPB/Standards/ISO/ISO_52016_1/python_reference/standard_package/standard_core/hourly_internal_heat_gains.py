"""Hourly internal heat-gain helpers for ISO 52016-1 Clause 6.5.12."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6512_hourly_internal_heat_gains.json"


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


def _as_fraction(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0 or number > 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def load_hourly_internal_heat_gains_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for Clause 6.5.12 hourly internal heat-gain helpers.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.12
        Annex: None
        Equation/Table: Equations (64), (65), and (66); Table 18 input metadata
        Audit ID: ISO52016_CLAUSE_6512_METADATA
        Normative status: normative equations with external EPB-module input sources

    Mathematical form:
        Read-only metadata lookup; no internal heat-gain calculation is performed.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Metadata describing implemented Clause 6.5.12 helper equations and input dependencies.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Metadata only; no heat-flow sign convention is applied.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.34 Clause 6.5.12 helper layer.

    Limitations:
        - Does not validate completeness against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_internal_heat_gains_metadata()["clause"]
        '6.5.12'

    Tests:
        Unit tests:
            - tests/test_hourly_internal_heat_gains.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def overall_internal_heat_gains_without_unconditioned_zones_64_w(
    direct_internal_heat_gains_conditioned_zone_w: float,
) -> float:
    """
    Summary:
        Return hourly internal heat gains into a thermally conditioned zone without adjacent internal unconditioned-zone attribution.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.12.1
        Annex: None
        Equation/Table: Equation (64)
        Audit ID: ISO52016_EQ_64
        Normative status: normative

    Mathematical form:
        Φ_int,ztc,t = Φ_int,dir,ztc,t.

    Parameters:
        direct_internal_heat_gains_conditioned_zone_w:
            Type: float
            Unit: W
            Meaning: Direct internal heat gains inside the thermally conditioned zone at the hourly interval.
            Valid range: any numeric value; negative values represent cold sources.
            Source: Clause 6.5.12.2 / Equation (66), explicit input, or upstream EPB-module calculation

    Returns:
        Type: float
        Unit: W
        Meaning: Overall hourly internal heat gains into the thermally conditioned zone.

    Assumptions:
        - No adjacent internal thermally unconditioned-zone gains are attributed.
        - Direct gains have already been calculated or explicitly supplied.

    Sign convention:
        - Positive values add heat to the zone.
        - Negative values remove heat from the zone and represent cold sources.

    Unit convention:
        - All heat flow rates are W.

    Applicability:
        - Applies to the hourly method for thermally conditioned zones without adjacent internal unconditioned-zone attribution.

    Limitations:
        - Does not calculate the direct gains themselves.
        - Does not evaluate whether a neighboring unconditioned zone is internal or external type.

    Raises:
        ValueError: If the input is non-numeric.

    Examples:
        >>> overall_internal_heat_gains_without_unconditioned_zones_64_w(125.0)
        125.0

    Tests:
        Unit tests:
            - tests/test_hourly_internal_heat_gains.py::test_equation_64_without_adjacent_unconditioned_zone
            - tests/test_hourly_internal_heat_gains.py::test_negative_cold_source_sign_convention
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _as_float(direct_internal_heat_gains_conditioned_zone_w, "direct_internal_heat_gains_conditioned_zone_w")


def overall_internal_heat_gains_with_unconditioned_zones_65_w(
    direct_internal_heat_gains_conditioned_zone_w: float,
    adjacent_unconditioned_zone_gains: list[dict[str, float]],
) -> float:
    """
    Summary:
        Calculate hourly internal heat gains into a thermally conditioned zone with attributed internal unconditioned-zone gains.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.12.1
        Annex: None
        Equation/Table: Equation (65)
        Audit ID: ISO52016_EQ_65
        Normative status: normative

    Mathematical form:
        Φ_int,ztc,t = Φ_int,dir,ztc,t + Σ[(1 - b_ztu,m) · F_ztc,ztu,m · Φ_int,dir,ztu,t].

    Parameters:
        direct_internal_heat_gains_conditioned_zone_w:
            Type: float
            Unit: W
            Meaning: Direct internal heat gains inside the thermally conditioned zone at the hourly interval.
            Valid range: any numeric value; negative values represent cold sources.
            Source: Clause 6.5.12.2 / Equation (66), explicit input, or upstream EPB-module calculation
        adjacent_unconditioned_zone_gains:
            Type: list[dict[str, float]]
            Unit: mixed W and dimensionless factors
            Meaning: Per-unconditioned-zone terms with adjustment_factor_b, distribution_factor, and direct_internal_heat_gains_w.
            Valid range: adjustment_factor_b in [0, 1], distribution_factor in [0, 1], direct_internal_heat_gains_w numeric
            Source: Clause 6.4.5 for b and F; Clause 6.5.12.2 / Equation (66) for direct unconditioned-zone gains

    Returns:
        Type: float
        Unit: W
        Meaning: Overall hourly internal heat gains into the thermally conditioned zone.

    Assumptions:
        - Adjacent unconditioned-zone terms are already limited to internal-type thermally unconditioned zones.
        - Adjustment and distribution factors are explicitly supplied and are not inferred here.

    Sign convention:
        - Positive values add heat to the conditioned zone.
        - Negative unconditioned-zone gains reduce the conditioned-zone heat-gain contribution.

    Unit convention:
        - Heat flow rates are W; b and F factors are dimensionless.

    Applicability:
        - Applies to hourly internal heat gains for thermally conditioned zones with adjacent internal thermally unconditioned zones.

    Limitations:
        - Does not calculate b_ztu,m or F_ztc,ztu,m.
        - Does not classify adjacent thermally unconditioned zones as internal or external type.

    Raises:
        ValueError: If input structure, factors, or heat-gain values are invalid.

    Examples:
        >>> overall_internal_heat_gains_with_unconditioned_zones_65_w(100.0, [{"adjustment_factor_b": 0.4, "distribution_factor": 0.5, "direct_internal_heat_gains_w": 20.0}])
        106.0

    Tests:
        Unit tests:
            - tests/test_hourly_internal_heat_gains.py::test_equation_65_with_adjacent_unconditioned_zone
            - tests/test_hourly_internal_heat_gains.py::test_equation_65_zero_distribution_boundary
            - tests/test_hourly_internal_heat_gains.py::test_equation_65_rejects_invalid_factors
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    total = _as_float(direct_internal_heat_gains_conditioned_zone_w, "direct_internal_heat_gains_conditioned_zone_w")
    if not isinstance(adjacent_unconditioned_zone_gains, list):
        raise ValueError("adjacent_unconditioned_zone_gains must be a list")
    for index, item in enumerate(adjacent_unconditioned_zone_gains):
        if not isinstance(item, dict):
            raise ValueError(f"adjacent_unconditioned_zone_gains[{index}] must be an object")
        for key in ["adjustment_factor_b", "distribution_factor", "direct_internal_heat_gains_w"]:
            if key not in item:
                raise ValueError(f"adjacent_unconditioned_zone_gains[{index}] missing {key}")
        b_factor = _as_fraction(item["adjustment_factor_b"], f"adjacent_unconditioned_zone_gains[{index}].adjustment_factor_b")
        distribution = _as_fraction(item["distribution_factor"], f"adjacent_unconditioned_zone_gains[{index}].distribution_factor")
        gains = _as_float(item["direct_internal_heat_gains_w"], f"adjacent_unconditioned_zone_gains[{index}].direct_internal_heat_gains_w")
        total += (1.0 - b_factor) * distribution * gains
    return total


def direct_internal_heat_gain_sources_66_w(
    specific_internal_heat_flow_occupants_w_m2: float,
    specific_internal_heat_flow_appliances_w_m2: float,
    specific_internal_heat_flow_lighting_w_m2: float,
    specific_internal_heat_flow_hot_water_systems_w_m2: float,
    specific_internal_heat_flow_hvac_w_m2: float,
    specific_internal_heat_flow_processes_w_m2: float,
    useful_floor_area_m2: float,
) -> float:
    """
    Summary:
        Calculate direct hourly internal heat gains in a thermal zone from specific internal heat-flow sources.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.12.2
        Annex: None
        Equation/Table: Equation (66); Table 18 input metadata
        Audit ID: ISO52016_EQ_66
        Normative status: normative equation with external EPB-module input sources

    Mathematical form:
        Φ_int,dir,zt,t = (q_int,oc + q_int,A + q_int,L + q_int,WA + q_int,HVAC + q_int,proc) · A_use,zt.

    Parameters:
        specific_internal_heat_flow_occupants_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Specific internal heat flow due to occupants.
            Valid range: any numeric value; negative values represent cold sources only when physically justified.
            Source: EPB module M1-6 or explicit input
        specific_internal_heat_flow_appliances_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Specific internal heat flow due to appliances.
            Valid range: any numeric value
            Source: EPB module M1-6 or explicit input
        specific_internal_heat_flow_lighting_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Specific recoverable heat flow from lighting.
            Valid range: any numeric value
            Source: EPB module M9-1 or explicit input
        specific_internal_heat_flow_hot_water_systems_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Specific recoverable heat flow from hot-water, mains-water, and sewage systems.
            Valid range: any numeric value
            Source: EPB modules M3-1 and M8-1 or explicit input
        specific_internal_heat_flow_hvac_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Specific recoverable heat flow from or to heating, cooling, and ventilation systems.
            Valid range: any numeric value; negative values are permitted for heat extraction.
            Source: EPB modules M3-1, M4-1, and M5-1 or explicit input
        specific_internal_heat_flow_processes_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Specific recoverable heat flow from or to processes and goods.
            Valid range: any numeric value; negative values are permitted for cold sources.
            Source: EPB module M1-6 or explicit input
        useful_floor_area_m2:
            Type: float
            Unit: m²
            Meaning: Useful floor area of the thermal zone.
            Valid range: >= 0 m²
            Source: Clause 6.4.3 geometry input/output

    Returns:
        Type: float
        Unit: W
        Meaning: Direct internal heat gains inside the thermal zone at the hourly interval.

    Assumptions:
        - All specific heat-flow rates are already converted to W/m² for the same zone and hour.
        - Recoverable system losses are included only if supplied by the caller.

    Sign convention:
        - Positive values add heat to the zone.
        - Negative values remove heat from the zone and represent cold sources.

    Unit convention:
        - Specific gains are W/m²; useful floor area is m²; result is W.

    Applicability:
        - Applies to thermally conditioned and thermally unconditioned zones in the hourly method.

    Limitations:
        - Does not calculate occupant, appliance, lighting, water, HVAC, process, or goods profiles from external EPB modules.
        - Does not apply any schedule, national choice, or default profile.

    Raises:
        ValueError: If an input is non-numeric or if useful_floor_area_m2 is negative.

    Examples:
        >>> direct_internal_heat_gain_sources_66_w(2.0, 1.0, 3.0, 0.5, 0.7, -0.2, 50.0)
        350.0

    Tests:
        Unit tests:
            - tests/test_hourly_internal_heat_gains.py::test_equation_66_direct_sources_normal_case
            - tests/test_hourly_internal_heat_gains.py::test_equation_66_zero_area_boundary
            - tests/test_hourly_internal_heat_gains.py::test_negative_cold_source_sign_convention
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    area = _as_non_negative_float(useful_floor_area_m2, "useful_floor_area_m2")
    specific_terms = [
        _as_float(specific_internal_heat_flow_occupants_w_m2, "specific_internal_heat_flow_occupants_w_m2"),
        _as_float(specific_internal_heat_flow_appliances_w_m2, "specific_internal_heat_flow_appliances_w_m2"),
        _as_float(specific_internal_heat_flow_lighting_w_m2, "specific_internal_heat_flow_lighting_w_m2"),
        _as_float(specific_internal_heat_flow_hot_water_systems_w_m2, "specific_internal_heat_flow_hot_water_systems_w_m2"),
        _as_float(specific_internal_heat_flow_hvac_w_m2, "specific_internal_heat_flow_hvac_w_m2"),
        _as_float(specific_internal_heat_flow_processes_w_m2, "specific_internal_heat_flow_processes_w_m2"),
    ]
    return sum(specific_terms) * area


def summarize_hourly_internal_heat_gains_6_5_12(input_data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a small Clause 6.5.12 precheck calculation from explicit hourly internal heat-gain inputs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.12
        Annex: None
        Equation/Table: Equations (64), (65), and (66); Table 18 input metadata
        Audit ID: ISO52016_CLAUSE_6512_PRECHECK
        Normative status: implementation wrapper around normative equations

    Mathematical form:
        Evaluate Equation (66) for direct gains, then Equation (64) or Equation (65) depending on adjacent-zone input.

    Parameters:
        input_data:
            Type: dict[str, Any]
            Unit: mixed JSON-compatible object
            Meaning: User-facing input block for the Clause 6.5.12 precheck.
            Valid range: Must include useful_floor_area_m2 and six specific heat-flow source terms in W/m².
            Source: examples/minimal_case_example.json or user input file

    Returns:
        Type: dict[str, Any]
        Unit: mixed JSON-compatible object
        Meaning: Direct and overall internal heat gains with traceability metadata.

    Assumptions:
        - Specific gain source terms are explicit hourly values and are already synchronized to the same time interval.
        - Adjacent unconditioned-zone gain terms are explicitly supplied if Equation (65) is required.

    Sign convention:
        - Positive heat-gain values add heat to the zone.
        - Negative heat-gain values represent cold sources or heat extraction.

    Unit convention:
        - Specific gains are W/m²; area is m²; resulting heat flow is W.

    Applicability:
        - Applies to an hourly internal heat-gain precheck for one thermal zone and one time interval.

    Limitations:
        - Does not generate schedules or calculate source terms from external EPB modules.
        - Does not classify adjacent thermally unconditioned zones.

    Raises:
        ValueError: If required keys are missing or invalid.

    Examples:
        >>> summarize_hourly_internal_heat_gains_6_5_12({"useful_floor_area_m2": 50.0, "specific_internal_heat_flow_occupants_w_m2": 2.0, "specific_internal_heat_flow_appliances_w_m2": 1.0, "specific_internal_heat_flow_lighting_w_m2": 3.0, "specific_internal_heat_flow_hot_water_systems_w_m2": 0.5, "specific_internal_heat_flow_hvac_w_m2": 0.7, "specific_internal_heat_flow_processes_w_m2": -0.2})["direct_internal_heat_gains_w"]
        350.0

    Tests:
        Unit tests:
            - tests/test_hourly_internal_heat_gains.py::test_summarize_without_adjacent_zones
            - tests/test_hourly_internal_heat_gains.py::test_summarize_with_adjacent_zones
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(input_data, dict):
        raise ValueError("input_data must be an object")
    required = [
        "specific_internal_heat_flow_occupants_w_m2",
        "specific_internal_heat_flow_appliances_w_m2",
        "specific_internal_heat_flow_lighting_w_m2",
        "specific_internal_heat_flow_hot_water_systems_w_m2",
        "specific_internal_heat_flow_hvac_w_m2",
        "specific_internal_heat_flow_processes_w_m2",
        "useful_floor_area_m2",
    ]
    missing = [key for key in required if key not in input_data]
    if missing:
        raise ValueError(f"input_data missing required keys: {missing}")

    direct = direct_internal_heat_gain_sources_66_w(
        input_data["specific_internal_heat_flow_occupants_w_m2"],
        input_data["specific_internal_heat_flow_appliances_w_m2"],
        input_data["specific_internal_heat_flow_lighting_w_m2"],
        input_data["specific_internal_heat_flow_hot_water_systems_w_m2"],
        input_data["specific_internal_heat_flow_hvac_w_m2"],
        input_data["specific_internal_heat_flow_processes_w_m2"],
        input_data["useful_floor_area_m2"],
    )
    adjacent = input_data.get("adjacent_unconditioned_zone_gains", [])
    if adjacent:
        overall = overall_internal_heat_gains_with_unconditioned_zones_65_w(direct, adjacent)
        equation_path = "65"
        adjacent_status = "adjacent internal thermally unconditioned-zone gains included from explicit input"
    else:
        overall = overall_internal_heat_gains_without_unconditioned_zones_64_w(direct)
        equation_path = "64"
        adjacent_status = "no adjacent internal thermally unconditioned-zone gain attribution supplied"

    return {
        "clause": "6.5.12",
        "equations": ["64", "65", "66"],
        "selected_overall_gain_equation": equation_path,
        "audit_ids": ["ISO52016_EQ_64", "ISO52016_EQ_65", "ISO52016_EQ_66"],
        "direct_internal_heat_gains_w": direct,
        "overall_internal_heat_gains_w": overall,
        "adjacent_unconditioned_zone_status": adjacent_status,
        "implemented_status": "implemented",
        "limitations": [
            "Does not derive hourly source terms from EPB M1-6, M9-1, M3-1, M4-1, M5-1, or M8-1.",
            "Does not classify adjacent thermally unconditioned zones; Equation (65) terms must be supplied explicitly.",
        ],
    }
