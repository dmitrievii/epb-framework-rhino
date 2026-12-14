"""External Code.txt to neutral ISO 52016-1 Clause 7.2 case 600 adapter."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.68_external_code_to_neutral_case_schema_mapping_and_case600_adapter"
HOURS_PER_YEAR = 8760


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "external_code_case600_adapter_v068.json"


def _doc(summary: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 and 7.3, with data routes linked to Tables 16 to 18 and Clauses 6.5.4 to 6.5.15
        Annex: None
        Equation/Table: External-code neutral-case schema and case-600 adapter procedure, not a thermal equation
        Audit ID: {audit_id}
        Normative status: validation support procedure / external-code adapter

    Mathematical form:
        {mathematical_form}

    Parameters:
        neutral_case:
            Type: dict[str, object]
            Unit: mixed ISO 52016-1 validation-case data
            Meaning: Neutral case record containing weather, element-indexed solar data, geometry, envelope, systems, and output requests.
            Valid range: Object conforming to build_case600_neutral_schema_7_2.
            Source: package-generated case-600 adapter candidate or caller-supplied equivalent.
        hours:
            Type: int
            Unit: h
            Meaning: Number of hourly records to generate or validate.
            Valid range: 8760 for annual Clause 7.2 route.
            Source: caller or default.
        external_result:
            Type: dict[str, object] | None
            Unit: W, kWh, °C, h, status strings
            Meaning: Optional normalized external-code output metrics from the controlled Code.txt adapter run.
            Valid range: Output compatible with normalize_external_code_output_json_7_3.
            Source: previous external-code execution adapter.
        summary:
            Type: dict[str, object]
            Unit: mixed validation metadata
            Meaning: Summary returned by summarize_external_code_case600_adapter_7_2.
            Valid range: Mapping returned by this module.
            Source: this module.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory for generated adapter report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Stem for generated JSON and Markdown reports.
            Valid range: Non-empty filename-compatible string.
            Source: caller.

    Returns:
        Type: {returns}
        Unit: dimensionless metadata, h, W, kWh, °C, W/m², m², W/(m²·K), status strings, or report paths
        Meaning: Neutral schema, generated neutral case, mapping diagnostics, Code.txt runtime-injection payload, or report paths.

    Assumptions:
        - The neutral case is a controlled adapter candidate for the submitted external code, not a final BESTEST reference case.
        - External Code.txt collapses element direct and diffuse solar irradiance into one total irradiance series named I_sol.
        - External Code.txt treats infiltration_ach as an area-specific m³/(h·m²) quantity in its ventilation module.
        - BESTEST600 internal heat gain uses the corrected 4.167 W/m² value recorded from the EPB Center v3.00 guide.
        - The generated weather/solar series is deterministic structural adapter input unless replaced by a true Clause 7.2 weather/solar file.

    Sign convention:
        - External Code.txt combined load Phi_HC_ld_act is positive for heating and negative for cooling.
        - Adapter-normalized heating and cooling outputs are both stored as positive kWh.

    Unit convention:
        - Hourly loads are W.
        - Irradiance series are W/m².
        - Temperatures are °C.
        - Areas are m².
        - U-values are W/(m²·K).
        - Heat capacities are J/(m²·K) or J/K as explicitly labelled.

    Applicability:
        - Applies to v0.68 code-first validation adapter development for the submitted Code.txt external solver.
        - Applies before Excel macro execution and before final Clause 7.2 tolerance-based verification.

    Limitations:
        - {limitations}
        - This module does not execute arbitrary external source code. It builds and checks the payload required for a controlled external-code run.
        - This module does not execute Excel VBA macros.
        - This module does not certify conformance with EN ISO 52016-1 or any national legal requirement.

    Raises:
        ValueError: If required neutral-case fields or hourly series are missing or inconsistent.
        OSError: If report files cannot be written.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - v0_68_external_code_case600_adapter_mapping_no_final_clause72_claim

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_sequence(value: Any, name: str) -> Sequence[Any]:
    if not isinstance(value, Sequence) or isinstance(value, (str, bytes, bytearray)):
        raise ValueError(f"{name} must be a sequence")
    return value


def _constant_series(value: float, hours: int) -> list[float]:
    return [float(value)] * hours


def _sinusoidal_case600_adapter_weather(hours: int) -> dict[str, list[float]]:
    external_temperature: list[float] = []
    solar_altitude: list[float] = []
    solar_azimuth: list[float] = []
    direct_by_orientation = {key: [] for key in ["south", "north", "east", "west", "roof", "floor"]}
    diffuse_by_orientation = {key: [] for key in ["south", "north", "east", "west", "roof", "floor"]}
    for hour in range(hours):
        day = hour // 24
        hod = hour % 24
        daily = math.sin(2.0 * math.pi * (hod - 14.0) / 24.0)
        annual = math.sin(2.0 * math.pi * (day - 172.0) / 365.0)
        external_temperature.append(10.0 + 12.0 * annual + 5.0 * daily)
        sun = max(0.0, math.sin(math.pi * (hod - 6.0) / 12.0))
        seasonal = max(0.15, math.sin(math.pi * (day + 10.0) / 365.0))
        solar_altitude.append(60.0 * sun * seasonal)
        solar_azimuth.append(-90.0 + 180.0 * max(0.0, min(1.0, (hod - 6.0) / 12.0)))
        south_direct = 550.0 * sun * seasonal
        east_direct = 260.0 * max(0.0, math.sin(math.pi * (hod - 5.0) / 8.0)) * seasonal
        west_direct = 260.0 * max(0.0, math.sin(math.pi * (hod - 11.0) / 8.0)) * seasonal
        roof_direct = 450.0 * sun * seasonal
        diffuse = 80.0 * sun * seasonal
        direct_by_orientation["south"].append(south_direct)
        direct_by_orientation["north"].append(0.0)
        direct_by_orientation["east"].append(east_direct)
        direct_by_orientation["west"].append(west_direct)
        direct_by_orientation["roof"].append(roof_direct)
        direct_by_orientation["floor"].append(0.0)
        diffuse_by_orientation["south"].append(diffuse)
        diffuse_by_orientation["north"].append(0.25 * diffuse)
        diffuse_by_orientation["east"].append(0.5 * diffuse)
        diffuse_by_orientation["west"].append(0.5 * diffuse)
        diffuse_by_orientation["roof"].append(diffuse)
        diffuse_by_orientation["floor"].append(0.0)
    return {
        "external_air_temperature_c": external_temperature,
        "solar_altitude_angle_deg": solar_altitude,
        "solar_azimuth_angle_deg": solar_azimuth,
        "direct_solar_irradiance_by_orientation_w_m2": direct_by_orientation,
        "diffuse_solar_irradiance_by_orientation_w_m2": diffuse_by_orientation,
    }


def load_external_code_case600_adapter_metadata_v0_68() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_external_code_case600_adapter_metadata_v0_68.__doc__ = _doc(
    "Load the v0.68 external-code case-600 neutral-schema adapter metadata.",
    "ISO52016_PROC_7_2_7_3_EXTERNAL_CODE_CASE600_ADAPTER_METADATA",
    "metadata = JSON(data/external_code_case600_adapter_v068.json).",
    "dict[str, object] metadata",
    "tests/test_external_code_case600_adapter.py::test_metadata_loads_and_blocks_final_validation_claim",
    "The metadata records adapter status only and is not a Clause 7.2 pass/fail result.",
    "load_external_code_case600_adapter_metadata_v0_68()['case_identifier']",
    "'600'",
)


def build_case600_neutral_schema_7_2() -> dict[str, Any]:
    return {
        "schema_id": "iso52016_1_clause72_neutral_case_schema_v0_68",
        "case_identifier": "600",
        "hours_per_year": HOURS_PER_YEAR,
        "required_top_level_fields": [
            "case_id",
            "case_identifier",
            "calculation_method",
            "weather",
            "zone",
            "elements",
            "systems",
            "schedules",
            "output_requests",
        ],
        "required_weather_fields": [
            "external_air_temperature_c",
            "solar_altitude_angle_deg",
            "solar_azimuth_angle_deg",
            "direct_solar_irradiance_by_orientation_w_m2",
            "diffuse_solar_irradiance_by_orientation_w_m2",
        ],
        "required_element_fields": [
            "element_id",
            "external_code_name",
            "external_code_subtype",
            "external_code_type",
            "area_m2",
            "tilt_deg",
            "orientation_key",
            "thermal_resistance_m2k_w",
            "u_value_w_m2k",
            "mass_distribution_class",
            "heat_capacity_class",
        ],
        "required_external_code_runtime_globals": ["type_calculation", "Theta_e_air", "building_data_json"],
        "external_code_route": "hourly detailed",
        "lossy_mappings": [
            "Neutral direct_solar_irradiance_by_orientation_w_m2 and diffuse_solar_irradiance_by_orientation_w_m2 are summed into Code.txt element field I_sol.",
            "Neutral floor adiabatic boundary is mapped to Code.txt subtype AD, because Code.txt requires a floor element for A_use extraction.",
        ],
        "final_clause_7_2_validation_claimed": False,
    }


build_case600_neutral_schema_7_2.__doc__ = _doc(
    "Build the neutral schema used to map case 600 into the submitted external Code.txt input contract.",
    "ISO52016_PROC_7_2_CASE600_NEUTRAL_SCHEMA",
    "schema = required fields for case-600 neutral weather, element, system, schedule, and output-request blocks.",
    "dict[str, object] neutral schema metadata",
    "tests/test_external_code_case600_adapter.py::test_neutral_schema_contains_external_runtime_globals",
    "The schema is an adapter schema, not a full JSON Schema draft document and not a final Clause 7.2 reference input file.",
    "build_case600_neutral_schema_7_2()['case_identifier']",
    "'600'",
)


def build_case600_neutral_case_7_2(hours: int = HOURS_PER_YEAR) -> dict[str, Any]:
    if not isinstance(hours, int) or hours <= 0:
        raise ValueError("hours must be a positive integer")
    weather = _sinusoidal_case600_adapter_weather(hours)
    elements = [
        {"element_id": "floor_adiabatic", "external_code_name": "floor_adiabatic", "external_code_subtype": "AD", "external_code_type": "floor", "area_m2": 48.0, "tilt_deg": 180.0, "orientation_key": "floor", "thermal_resistance_m2k_w": 4.0, "u_value_w_m2k": None, "mass_distribution_class": "E", "heat_capacity_class": "light"},
        {"element_id": "roof_ext", "external_code_name": "roof_ext", "external_code_subtype": "OP", "external_code_type": "roof", "area_m2": 48.0, "tilt_deg": 0.0, "orientation_key": "roof", "thermal_resistance_m2k_w": 4.0, "u_value_w_m2k": None, "mass_distribution_class": "E", "heat_capacity_class": "light"},
        {"element_id": "north_wall", "external_code_name": "north_wall", "external_code_subtype": "OP", "external_code_type": "wall", "area_m2": 16.2, "tilt_deg": 90.0, "orientation_key": "north", "thermal_resistance_m2k_w": 2.0, "u_value_w_m2k": None, "mass_distribution_class": "E", "heat_capacity_class": "light"},
        {"element_id": "east_wall", "external_code_name": "east_wall", "external_code_subtype": "OP", "external_code_type": "wall", "area_m2": 21.6, "tilt_deg": 90.0, "orientation_key": "east", "thermal_resistance_m2k_w": 2.0, "u_value_w_m2k": None, "mass_distribution_class": "E", "heat_capacity_class": "light"},
        {"element_id": "west_wall", "external_code_name": "west_wall", "external_code_subtype": "OP", "external_code_type": "wall", "area_m2": 21.6, "tilt_deg": 90.0, "orientation_key": "west", "thermal_resistance_m2k_w": 2.0, "u_value_w_m2k": None, "mass_distribution_class": "E", "heat_capacity_class": "light"},
        {"element_id": "south_wall_opaque", "external_code_name": "south_wall_opaque", "external_code_subtype": "OP", "external_code_type": "wall", "area_m2": 4.2, "tilt_deg": 90.0, "orientation_key": "south", "thermal_resistance_m2k_w": 2.0, "u_value_w_m2k": None, "mass_distribution_class": "E", "heat_capacity_class": "light"},
        {"element_id": "south_window", "external_code_name": "south_window", "external_code_subtype": "W", "external_code_type": "wall", "area_m2": 12.0, "tilt_deg": 90.0, "orientation_key": "south", "thermal_resistance_m2k_w": 0.25, "u_value_w_m2k": 3.0, "mass_distribution_class": "E", "heat_capacity_class": "light"},
    ]
    return {
        "case_id": "BESTEST600_NEUTRAL_ADAPTER_CANDIDATE",
        "case_identifier": "600",
        "source_status": "deterministic_adapter_candidate_not_final_bestest_reference_input",
        "calculation_method": "hourly_detailed_external_code",
        "hours_per_year": hours,
        "time_step_h": 1.0,
        "zone": {"zone_id": "Z_CASE600", "useful_floor_area_m2": 48.0, "air_volume_m3": 129.6, "width_m": 6.0, "length_m": 8.0, "height_m": 2.7},
        "elements": elements,
        "weather": weather,
        "systems": {"heating_available_power_w": 100000.0, "cooling_available_power_w": -100000.0, "heating_setpoint_day_c": 20.0, "heating_setpoint_night_c": 18.0, "cooling_setpoint_c": 27.0, "heating_convective_fraction": 1.0, "cooling_convective_fraction": 1.0},
        "schedules": {"internal_heat_gain_w_m2": _constant_series(4.167, hours), "mechanical_ventilation_m3_h_m2": _constant_series(0.0, hours), "infiltration_area_specific_m3_h_m2": 0.5, "heat_recovery_efficiency": 0.0},
        "ground_properties_for_external_code_contract": {"effective_floor_resistance_Rf_eff": 5.0, "ground_layer_capacity_Kg_0.5m": 1000000.0, "ground_layer_resistance_Rg_0.5m": 1.0, "virtual_layer_resistance_R_vi": 1.0, "monthly_virtual_ground_temps_theta_vi_m": _constant_series(10.0, 12), "monthly_ground_heat_transfer_coeffs_Hg_an_m": _constant_series(0.0, 12), "temperature_adjusted_seasonal_heating_coeff_H_g_H_adj_ztc": 0.0, "temperature_adjusted_seasonal_cooling_coeff_H_g_C_adj_ztc": 0.0},
        "output_requests": ["annual_heating_kwh", "annual_cooling_kwh", "monthly_heating_cooling_kwh", "hourly_indoor_air_temperature_c", "hourly_operative_temperature_c", "january_4_hourly_slice", "july_27_hourly_slice"],
    }


build_case600_neutral_case_7_2.__doc__ = _doc(
    "Generate the deterministic neutral case-600 adapter candidate for the submitted external detailed code.",
    "ISO52016_PROC_7_2_CASE600_NEUTRAL_CASE_GENERATOR",
    "neutral_case = f(8760 h, case600 geometry skeleton, deterministic adapter weather, corrected internal gain, external-code contract fields).",
    "dict[str, object] neutral case data",
    "tests/test_external_code_case600_adapter.py::test_generated_neutral_case_has_8760_hour_weather_and_solar_routes",
    "The generated weather/solar series is deterministic adapter input, not the true BESTEST DRYCOLD Clause 7.2 weather file.",
    "build_case600_neutral_case_7_2()['hours_per_year']",
    "8760",
)


def validate_case600_neutral_case_7_2(neutral_case: Mapping[str, Any]) -> dict[str, Any]:
    case = _as_mapping(neutral_case, "neutral_case")
    schema = build_case600_neutral_schema_7_2()
    blockers: list[str] = []
    warnings: list[str] = []
    for field in schema["required_top_level_fields"]:
        if field not in case:
            blockers.append(f"missing_top_level_field:{field}")
    hours = int(case.get("hours_per_year", 0) or 0)
    if hours != HOURS_PER_YEAR:
        blockers.append(f"hours_per_year_must_be_8760_for_clause72_route:{hours}")
    weather = case.get("weather", {})
    if isinstance(weather, Mapping):
        for field in schema["required_weather_fields"]:
            if field not in weather:
                blockers.append(f"missing_weather_field:{field}")
        for scalar in ["external_air_temperature_c", "solar_altitude_angle_deg", "solar_azimuth_angle_deg"]:
            if scalar in weather:
                values = _as_sequence(weather[scalar], f"weather.{scalar}")
                if len(values) != hours:
                    blockers.append(f"weather_series_length_mismatch:{scalar}:{len(values)}")
        for indexed in ["direct_solar_irradiance_by_orientation_w_m2", "diffuse_solar_irradiance_by_orientation_w_m2"]:
            if indexed in weather:
                orientation_map = _as_mapping(weather[indexed], f"weather.{indexed}")
                for orientation, series in orientation_map.items():
                    values = _as_sequence(series, f"weather.{indexed}.{orientation}")
                    if len(values) != hours:
                        blockers.append(f"solar_series_length_mismatch:{indexed}:{orientation}:{len(values)}")
    else:
        blockers.append("weather_must_be_object")
    elements = case.get("elements", [])
    if not isinstance(elements, list) or not elements:
        blockers.append("elements_must_be_non_empty_list")
    else:
        ids = set()
        orientation_keys = set()
        for i, element in enumerate(elements):
            element_map = _as_mapping(element, f"elements[{i}]")
            for field in schema["required_element_fields"]:
                if field not in element_map:
                    blockers.append(f"elements[{i}]_missing_field:{field}")
            element_id = element_map.get("element_id")
            if element_id in ids:
                blockers.append(f"duplicate_element_id:{element_id}")
            ids.add(element_id)
            orientation_keys.add(element_map.get("orientation_key"))
        for key in orientation_keys:
            if isinstance(weather, Mapping):
                if key not in _as_mapping(weather.get("direct_solar_irradiance_by_orientation_w_m2", {}), "direct map"):
                    blockers.append(f"missing_direct_solar_orientation:{key}")
                if key not in _as_mapping(weather.get("diffuse_solar_irradiance_by_orientation_w_m2", {}), "diffuse map"):
                    blockers.append(f"missing_diffuse_solar_orientation:{key}")
    warnings.extend(schema["lossy_mappings"])
    if case.get("source_status") != "final_bestest_reference_input":
        warnings.append("neutral_case_source_is_adapter_candidate_not_final_bestest_reference_input")
    return {"status": "valid_for_external_code_mapping" if not blockers else "blocked", "blockers": blockers, "warnings": warnings, "hours": hours, "element_count": len(elements) if isinstance(elements, list) else 0}


validate_case600_neutral_case_7_2.__doc__ = _doc(
    "Validate the generated or supplied neutral case-600 record before mapping it to Code.txt inputs.",
    "ISO52016_PROC_7_2_CASE600_NEUTRAL_CASE_VALIDATION",
    "status = f(required fields, 8760-hour weather lengths, element uniqueness, solar orientation coverage).",
    "dict[str, object] validation status",
    "tests/test_external_code_case600_adapter.py::test_validate_neutral_case_accepts_generated_case_with_warnings",
    "Validation checks data completeness and mapping readiness; it does not compare results to BESTEST reference tables.",
    "validate_case600_neutral_case_7_2(build_case600_neutral_case_7_2())['status']",
    "'valid_for_external_code_mapping'",
)


def map_case600_neutral_case_to_external_code_inputs_7_2(neutral_case: Mapping[str, Any]) -> dict[str, Any]:
    case = dict(_as_mapping(neutral_case, "neutral_case"))
    validation = validate_case600_neutral_case_7_2(case)
    if validation["blockers"]:
        raise ValueError(f"neutral case cannot be mapped: {validation['blockers']}")
    hours = int(case["hours_per_year"])
    weather = _as_mapping(case["weather"], "weather")
    direct = _as_mapping(weather["direct_solar_irradiance_by_orientation_w_m2"], "direct solar map")
    diffuse = _as_mapping(weather["diffuse_solar_irradiance_by_orientation_w_m2"], "diffuse solar map")
    external_elements: list[dict[str, Any]] = []
    for element in _as_sequence(case["elements"], "elements"):
        item = _as_mapping(element, "element")
        orientation = str(item["orientation_key"])
        direct_series = _as_sequence(direct[orientation], f"direct.{orientation}")
        diffuse_series = _as_sequence(diffuse[orientation], f"diffuse.{orientation}")
        total_solar = [float(direct_series[i]) + float(diffuse_series[i]) for i in range(hours)]
        mapped = {
            "name": item["external_code_name"],
            "subtype": item["external_code_subtype"],
            "type": item["external_code_type"],
            "mass_class": item["mass_distribution_class"],
            "heat_cap_class_op": item["heat_capacity_class"],
            "area": float(item["area_m2"]),
            "inclination": float(item["tilt_deg"]),
            "I_sol": total_solar,
            "type_class": item.get("external_code_type_class", ""),
        }
        if item.get("thermal_resistance_m2k_w") is not None:
            mapped["Rc_val"] = float(item["thermal_resistance_m2k_w"])
        if item.get("u_value_w_m2k") is not None:
            mapped["u_value"] = float(item["u_value_w_m2k"])
        external_elements.append(mapped)
    schedules = _as_mapping(case["schedules"], "schedules")
    ground = _as_mapping(case["ground_properties_for_external_code_contract"], "ground_properties_for_external_code_contract")
    building_data = [
        {
            "building_id": case["case_id"],
            "energy_profile": {
                "total_performance": {"total_internal_load_w_m2": list(_as_sequence(schedules["internal_heat_gain_w_m2"], "internal_heat_gain_w_m2"))},
                "ventilation": {
                    "ventilation_air_m3_h_m2": list(_as_sequence(schedules["mechanical_ventilation_m3_h_m2"], "mechanical_ventilation_m3_h_m2")),
                    "infiltration_ach": float(schedules["infiltration_area_specific_m3_h_m2"]),
                    "average_heat_recovery_efficiency": float(schedules["heat_recovery_efficiency"]),
                },
            },
            "ground_properties": {"final_report_summary": dict(ground)},
            "zones": {case["zone"]["zone_id"]: {"elements": external_elements}},
        }
    ]
    building_data_json = json.dumps(building_data, separators=(",", ":"), ensure_ascii=False)
    return {
        "status": "mapped_to_external_code_contract",
        "case_id": case["case_id"],
        "case_identifier": case["case_identifier"],
        "runtime_globals": {"type_calculation": "hourly detailed", "Theta_e_air": list(_as_sequence(weather["external_air_temperature_c"], "external_air_temperature_c")), "building_data_json": building_data_json},
        "building_data": building_data,
        "mapping_diagnostics": validation,
        "external_code_expected_entrypoint": "main(building_data_json)",
        "lossy_mappings_applied": build_case600_neutral_schema_7_2()["lossy_mappings"],
        "final_clause_7_2_validation_claimed": False,
    }


map_case600_neutral_case_to_external_code_inputs_7_2.__doc__ = _doc(
    "Map a neutral case-600 record to the runtime globals and JSON input structure expected by submitted Code.txt.",
    "ISO52016_PROC_7_2_CASE600_EXTERNAL_CODE_MAPPING",
    "Code.txt payload = {type_calculation='hourly detailed', Theta_e_air=weather[8760], building_data_json=JSON(building with zones/elements)}.",
    "dict[str, object] external-code payload and diagnostics",
    "tests/test_external_code_case600_adapter.py::test_map_neutral_case_to_external_code_runtime_globals_and_json_payload",
    "The mapping sums direct and diffuse solar into total I_sol because Code.txt has no separate direct/diffuse element fields.",
    "map_case600_neutral_case_to_external_code_inputs_7_2(build_case600_neutral_case_7_2())['runtime_globals']['type_calculation']",
    "'hourly detailed'",
)


def build_external_code_case600_execution_plan_7_2(neutral_case: Mapping[str, Any] | None = None) -> dict[str, Any]:
    case = build_case600_neutral_case_7_2() if neutral_case is None else dict(_as_mapping(neutral_case, "neutral_case"))
    payload = map_case600_neutral_case_to_external_code_inputs_7_2(case)
    return {
        "status": "ready_for_controlled_external_code_run",
        "execution_order": [
            "read submitted Code.txt",
            "exec Code.txt in isolated namespace with __name__ != '__main__'",
            "inject runtime_globals.type_calculation",
            "inject runtime_globals.Theta_e_air",
            "call main(runtime_globals.building_data_json)",
            "normalize returned output JSON using normalize_external_code_output_json_7_3",
        ],
        "runtime_globals_required": list(payload["runtime_globals"].keys()),
        "entrypoint": payload["external_code_expected_entrypoint"],
        "payload_size_bytes": len(payload["runtime_globals"]["building_data_json"].encode("utf-8")),
        "hours": len(payload["runtime_globals"]["Theta_e_air"]),
        "final_clause_7_2_validation_claimed": False,
    }


build_external_code_case600_execution_plan_7_2.__doc__ = _doc(
    "Build the controlled execution plan for running Code.txt with the mapped case-600 adapter payload.",
    "ISO52016_PROC_7_2_CASE600_EXTERNAL_CODE_EXECUTION_PLAN",
    "plan = ordered runtime-injection steps plus payload size and expected entrypoint.",
    "dict[str, object] execution plan",
    "tests/test_external_code_case600_adapter.py::test_execution_plan_identifies_controlled_runtime_injection",
    "This function builds a plan and payload diagnostics; it does not execute external source code.",
    "build_external_code_case600_execution_plan_7_2()['entrypoint']",
    "'main(building_data_json)'",
)


def summarize_external_code_case600_adapter_7_2(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metadata = load_external_code_case600_adapter_metadata_v0_68()
    data = dict(input_data or {})
    neutral_case = data.get("neutral_case") if isinstance(data.get("neutral_case"), Mapping) else build_case600_neutral_case_7_2()
    schema = build_case600_neutral_schema_7_2()
    validation = validate_case600_neutral_case_7_2(neutral_case)
    mapping_summary: dict[str, Any] | None = None
    execution_plan: dict[str, Any] | None = None
    if not validation["blockers"]:
        mapped = map_case600_neutral_case_to_external_code_inputs_7_2(neutral_case)
        runtime_globals = _as_mapping(mapped["runtime_globals"], "runtime_globals")
        building_data = _as_sequence(mapped["building_data"], "building_data")
        zone_id = next(iter(_as_mapping(_as_mapping(building_data[0], "building")["zones"], "zones")))
        mapping_summary = {
            "status": mapped["status"],
            "runtime_global_names": sorted(runtime_globals.keys()),
            "building_count": len(building_data),
            "zone_id": zone_id,
            "element_count": len(_as_sequence(_as_mapping(_as_mapping(_as_mapping(building_data[0], "building")["zones"], "zones")[zone_id], "zone")["elements"], "elements")),
            "theta_e_air_hours": len(_as_sequence(runtime_globals["Theta_e_air"], "Theta_e_air")),
            "building_data_json_size_bytes": len(str(runtime_globals["building_data_json"]).encode("utf-8")),
            "lossy_mappings_applied": mapped["lossy_mappings_applied"],
        }
        execution_plan = build_external_code_case600_execution_plan_7_2(neutral_case)
    external_result = data.get("external_result") if isinstance(data.get("external_result"), Mapping) else metadata.get("external_code_case600_adapter_result")
    return {
        "package_version": PACKAGE_VERSION,
        "standard": STANDARD_NAME,
        "standard_version": STANDARD_VERSION,
        "case_identifier": "600",
        "status": "case600_external_code_adapter_mapped_no_final_clause72_validation_claimed",
        "neutral_schema": schema,
        "neutral_case_validation": validation,
        "external_code_mapping_summary": mapping_summary,
        "external_code_execution_plan": execution_plan,
        "external_code_adapter_result": external_result,
        "comparison_status": "external_code_result_recorded_but_not_compared_to_final_bestest_reference_tables",
        "release_blockers": metadata.get("release_blockers", []),
        "known_mapping_gaps": metadata.get("known_mapping_gaps", []),
        "final_clause_7_2_validation_claimed": False,
        "next_step": "v0.69_external_code_case600_reference_table_comparison_and_tolerance_draft",
    }


summarize_external_code_case600_adapter_7_2.__doc__ = _doc(
    "Summarize the v0.68 Code.txt-to-neutral-case-schema mapping and case-600 adapter status.",
    "ISO52016_PROC_7_2_CASE600_EXTERNAL_CODE_ADAPTER_SUMMARY",
    "summary = f(neutral schema, generated case validation, external-code JSON/runtime mapping, optional normalized external run metrics, blockers).",
    "dict[str, object] adapter summary",
    "tests/test_external_code_case600_adapter.py::test_summary_records_mapping_and_no_final_validation_claim",
    "The summary records adapter readiness and optional external-run metrics, not a final Clause 7.2 pass/fail result.",
    "summarize_external_code_case600_adapter_7_2()['final_clause_7_2_validation_claimed']",
    "False",
)


def write_external_code_case600_adapter_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    summary_map = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(summary_map, indent=2, ensure_ascii=False), encoding="utf-8")
    validation = _as_mapping(summary_map.get("neutral_case_validation", {}), "neutral_case_validation")
    mapping = _as_mapping(summary_map.get("external_code_mapping_summary", {}) or {}, "external_code_mapping_summary")
    external_result = _as_mapping(summary_map.get("external_code_adapter_result", {}) or {}, "external_code_adapter_result")
    lines = [
        "# v0.68 external Code.txt case-600 adapter",
        "",
        f"Package version: `{summary_map.get('package_version')}`",
        f"Case identifier: `{summary_map.get('case_identifier')}`",
        "",
        "## Status",
        "",
        f"- Adapter status: `{summary_map.get('status')}`",
        f"- Neutral-case validation: `{validation.get('status')}`",
        f"- Final Clause 7.2 validation claimed: `{summary_map.get('final_clause_7_2_validation_claimed')}`",
        f"- Comparison status: `{summary_map.get('comparison_status')}`",
        "",
        "## Mapping summary",
        "",
        f"- Runtime globals: `{', '.join(mapping.get('runtime_global_names', []))}`",
        f"- Hours: `{mapping.get('theta_e_air_hours')}`",
        f"- Elements mapped: `{mapping.get('element_count')}`",
        f"- Building JSON size: `{mapping.get('building_data_json_size_bytes')}` bytes",
        "",
        "## External run metrics recorded",
        "",
        f"- Status: `{external_result.get('status')}`",
        f"- Heating: `{external_result.get('total_heating_kwh')}` kWh",
        f"- Cooling: `{external_result.get('total_cooling_kwh')}` kWh",
        f"- Indoor air min/max: `{external_result.get('indoor_air_temperature_min_c')}` / `{external_result.get('indoor_air_temperature_max_c')}` °C",
        "",
        "## Next step",
        "",
        f"`{summary_map.get('next_step')}`",
    ]
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_external_code_case600_adapter_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the v0.68 external Code.txt case-600 adapter summary.",
    "ISO52016_PROC_7_2_WRITE_CASE600_EXTERNAL_CODE_ADAPTER_REPORT",
    "files = write(JSON(summary), Markdown(summary headline metrics)).",
    "dict[str, str] report file paths",
    "tests/test_external_code_case600_adapter.py::test_write_case600_adapter_report_files",
    "Report writing preserves adapter metadata but does not execute external code or Excel macros.",
    "write_external_code_case600_adapter_report_files({'package_version':'v','case_identifier':'600','status':'s','final_clause_7_2_validation_claimed':False,'neutral_case_validation':{},'external_code_mapping_summary':{},'external_code_adapter_result':{}}, tmp_path, 'r')['json'].endswith('.json')",
    "True",
)
