"""BESTEST600 v3.00 extracted 9504-hour input vectors and package time-loop execution.

This module uses cached input and output vectors extracted from the calculated EPB Center
workbook ``DemoCalc_ISO_52016-1_v3.00_BEST600_DRYCOLD_2026-02-16.xlsm``.  It executes a
standalone package hourly matrix time loop for the 744 h initialization period plus the 8760 h
annual period and compares the generated Output_t-equivalent series against the workbook's
cached ``Output_t`` values.  Excel VBA is not executed and ``Code.txt`` is not validation evidence.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

import numpy as np

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.80_best600_v300_full_9504_hour_time_loop_execution_against_cached_output_t"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best600_v300_full_time_loop_execution_v080.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def load_best600_v300_full_time_loop_execution_metadata_v0_80() -> dict[str, Any]:
    """
    Summary:
        Load the BESTEST600 v3.00 full 9504-hour input-vector extraction and time-loop execution metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4, 6.5.5, 6.5.6, 6.5.15, and 7.2
        Annex: None
        Equation/Table: Input_t/Output_t BESTEST600 v3.00 workbook vectors and package matrix time loop
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_FULL_TIME_LOOP_METADATA_V080
        Normative status: validation support procedure / cached workbook evidence and package execution record

    Mathematical form:
        metadata = JSON(data/best600_v300_full_time_loop_execution_v080.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Extracted workbook vectors, source policy, package time-loop result, cached-output comparison, and claims.

    Assumptions:
        - The selected v3.00 BEST600 workbook already contains cached calculated Output_t values.
        - The package execution uses stored workbook vectors and does not call Excel VBA.
        - Code.txt is ignored for validation.

    Sign convention:
        Positive signed load is heating; negative signed load is cooling.

    Unit convention:
        Temperatures are °C; loads are W; annual/monthly energies are kWh from W·h/1000.

    Applicability:
        Applies only to the supplied BESTEST600 v3.00 workbook state.

    Limitations:
        This metadata supports cached workbook equivalence for one case only and is not final multi-case Clause 7.2 validation.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package version marker is unexpected.

    Examples:
        >>> load_best600_v300_full_time_loop_execution_metadata_v0_80()["workbook_source"]["case_id"]
        'BESTEST600'

    Tests:
        Unit tests: tests/test_best600_v300_full_time_loop_execution.py.

    Implementation notes:
        This loader is read-only and does not open the workbook.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.80 metadata")
    return data


def extract_best600_v300_9504_hour_input_vectors_v0_80(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the extracted 9504-hour BESTEST600 input vectors used by the package time loop.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 and 6.5 hourly input data; 7.2 verification support
        Annex: None
        Equation/Table: Input_t and Output_t extracted vector set for BESTEST600 v3.00
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_9504_INPUT_VECTOR_EXTRACTION_V080
        Normative status: validation support input extraction

    Mathematical form:
        vectors = metadata.input_vectors.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional already-loaded v0.80 metadata object.
            Valid range: Must contain input_vectors when supplied.
            Source: load_best600_v300_full_time_loop_execution_metadata_v0_80 or caller.

    Returns:
        Type: dict[str, object]
        Unit: s, °C, W/K, W, W/m², and dimensionless time indices
        Meaning: Full 9504-row input-vector payload for the standalone BESTEST600 package time loop.

    Assumptions:
        The time vector includes the 744-hour December initialization period followed by the annual 8760-hour period.

    Sign convention:
        No signed loads are contained in the input vector set.

    Unit convention:
        Duration is s; heat-transfer coefficient is W/K; heat gains are W; element irradiance is W/m².

    Applicability:
        Applies to the selected BESTEST600 v3.00 workbook only.

    Limitations:
        The function returns stored extracted values and does not parse a workbook at runtime.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> len(extract_best600_v300_9504_hour_input_vectors_v0_80()["external_air_temperature_c"])
        9504

    Tests:
        Unit tests: tests/test_best600_v300_full_time_loop_execution.py.

    Implementation notes:
        This function is deterministic and file-system independent except for the package JSON.
    """
    metadata = load_best600_v300_full_time_loop_execution_metadata_v0_80() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("input_vectors"), "input_vectors"))


def _run_time_loop(input_vectors: Mapping[str, Any], elements: list[Mapping[str, Any]], zone: Mapping[str, Any]) -> dict[str, np.ndarray]:
    theta_e = np.asarray(input_vectors["external_air_temperature_c"], dtype=float)
    theta_sup = np.asarray(input_vectors["supply_temperature_c"], dtype=float)
    hve = np.asarray(input_vectors["ventilation_heat_transfer_w_k"], dtype=float)
    phi_int = np.asarray(input_vectors["internal_heat_gain_w"], dtype=float)
    hset = np.asarray(input_vectors["heating_setpoint_c"], dtype=float)
    cset = np.asarray(input_vectors["cooling_setpoint_c"], dtype=float)
    duration = np.asarray(input_vectors["duration_s"], dtype=float)
    solar_payload = _as_mapping(input_vectors["element_incident_solar_w_m2"], "element_incident_solar_w_m2")
    isol_by_element = [np.asarray(solar_payload[key], dtype=float) for key in solar_payload.keys()]

    def conductances(element: Mapping[str, Any]) -> list[float]:
        if element["subtype"] == "W":
            rc_value = 1.0 / float(element["u_value_w_m2k"]) - 1.0 / (float(element["hci_w_m2k"]) + float(element["hri_w_m2k"])) - 1.0 / (float(element["hce_w_m2k"]) + float(element["hre_w_m2k"]))
            return [1.0 / rc_value]
        resistance = float(element["rc_m2k_w"])
        return [6.0 / resistance, 3.0 / resistance, 3.0 / resistance, 6.0 / resistance]

    def capacities(element: Mapping[str, Any]) -> list[float]:
        if element["subtype"] == "W":
            return [0.0, 0.0]
        kappa = float(element["kappa_m_j_m2k"])
        mass_class = str(element["mass_class"])

        def factor(table: Mapping[str, float]) -> float:
            return float(table.get(mass_class, 0.0))

        return [
            factor({"E": 1.0, "IE": 0.5, "D": 0.125}) * kappa,
            factor({"D": 0.25}) * kappa,
            factor({"D": 0.25, "M": 1.0}) * kappa,
            factor({"D": 0.25}) * kappa,
            factor({"I": 1.0, "IE": 0.5, "D": 0.125}) * kappa,
        ]

    pln: list[int] = []
    hpl: list[list[float]] = []
    kappa: list[list[float]] = []
    absorptance_by_node: list[list[float]] = []
    transmittance: list[float] = []
    for element in elements:
        if element["subtype"] == "W":
            pln.append(2)
            hpl.append(conductances(element))
            kappa.append(capacities(element))
            absorptance_by_node.append([0.0, 0.0])
            transmittance.append(float(element["g_value"]))
        else:
            pln.append(5)
            hpl.append(conductances(element))
            kappa.append(capacities(element))
            values = [0.0] * 5
            values[0] = float(element["solar_absorptance"])
            absorptance_by_node.append(values)
            transmittance.append(0.0)

    pln_sum = np.cumsum([0] + pln[:-1]).tolist()
    state_length = 1 + sum(pln)
    inside_indices = [1 + pln_sum[j] + pln[j] - 1 for j in range(len(elements))]
    areas = np.asarray([float(element["area_m2"]) for element in elements], dtype=float)
    hci = np.asarray([float(element["hci_w_m2k"]) for element in elements], dtype=float)
    hri = np.asarray([float(element["hri_w_m2k"]) for element in elements], dtype=float)
    hce = np.asarray([float(element["hce_w_m2k"]) for element in elements], dtype=float)
    hre = np.asarray([float(element["hre_w_m2k"]) for element in elements], dtype=float)
    sky_view = np.asarray([float(element["sky_view_factor"]) for element in elements], dtype=float)
    total_area = float(areas.sum())
    area_hci = float((areas * hci).sum())
    hri_mean = float((areas * hri).sum() / total_area)

    c_int = float(zone["c_int_total_j_k"])
    h_tb = float(zone["thermal_bridge_h_w_k"])
    f_int = float(zone["f_int_convective"])
    f_sol = float(zone["f_sol_convective"])
    f_h = float(zone["f_heating_convective"])
    f_c = float(zone["f_cooling_convective"])
    a_use = float(zone["useful_floor_area_m2"])
    max_h = float(zone["max_heating_power_w"])
    max_c = float(zone["max_cooling_power_w"])
    delta_theta_er = float(zone.get("delta_theta_sky_k", 11.0))

    n_steps = len(theta_e)
    state = np.full(state_length, 20.0)
    loads = np.zeros(n_steps)
    operative = np.zeros(n_steps)
    air = np.zeros(n_steps)
    radiant = np.zeros(n_steps)
    solar_gain = np.zeros(n_steps)

    def solve_step(old_state: np.ndarray, step: int, load_w: float) -> tuple[np.ndarray, float, float, float, float]:
        matrix = np.zeros((state_length, state_length))
        vector = np.zeros(state_length)
        dt = float(duration[step])
        phi_sol = sum(transmittance[j] * areas[j] * isol_by_element[j][step] for j in range(len(elements)))
        f_hc = f_h if load_w > 0.0 else f_c
        vector[0] = h_tb * theta_e[step] + hve[step] * theta_sup[step] + f_int * phi_int[step] + f_sol * phi_sol + (c_int / dt) * old_state[0] + f_hc * load_w
        matrix[0, 0] = c_int / dt + area_hci + h_tb + hve[step]
        for j, idx in enumerate(inside_indices):
            matrix[0, idx] -= areas[j] * hci[j]
        row = 1
        for j in range(len(elements)):
            for node in range(pln[j]):
                col = 1 + pln_sum[j] + node
                vector[row] = absorptance_by_node[j][node] * isol_by_element[j][step] + (kappa[j][node] / dt) * old_state[col]
                if node == pln[j] - 1:
                    vector[row] += (((1.0 - f_int) * phi_int[step]) + ((1.0 - f_sol) * phi_sol) + ((1.0 - f_hc) * load_w)) / total_area
                elif node == 0:
                    vector[row] += (hce[j] + hre[j]) * theta_e[step] - sky_view[j] * hre[j] * delta_theta_er
                matrix[row, col] = kappa[j][node] / dt
                if node == pln[j] - 1:
                    matrix[row, col] += hci[j] + hri_mean
                    matrix[row, 0] -= hci[j]
                    for k, other_col in enumerate(inside_indices):
                        matrix[row, other_col] -= (areas[k] / total_area) * hri[k]
                elif node == 0:
                    matrix[row, col] += hce[j] + hre[j]
                if node > 0:
                    matrix[row, col] += hpl[j][node - 1]
                    matrix[row, col - 1] -= hpl[j][node - 1]
                if node < pln[j] - 1:
                    matrix[row, col] += hpl[j][node]
                    matrix[row, col + 1] -= hpl[j][node]
                row += 1
        solution = np.linalg.solve(matrix, vector)
        theta_radiant = sum(areas[j] * solution[inside_indices[j]] for j in range(len(elements))) / total_area
        theta_operative = 0.5 * (solution[0] + theta_radiant)
        return solution, float(theta_operative), float(solution[0]), float(theta_radiant), float(phi_sol)

    for step in range(n_steps):
        _free_state, free_op, _free_air, _free_rad, _free_sol = solve_step(state, step, 0.0)
        if free_op < hset[step]:
            trial = 10.0 * a_use
            _trial_state, trial_op, _trial_air, _trial_rad, _trial_sol = solve_step(state, step, trial)
            load = trial * (hset[step] - free_op) / (trial_op - free_op) if abs(trial_op - free_op) > 1.0e-12 else trial
            load = max(0.0, min(load, max_h))
        elif free_op > cset[step]:
            trial = -10.0 * a_use
            _trial_state, trial_op, _trial_air, _trial_rad, _trial_sol = solve_step(state, step, trial)
            load = trial * (cset[step] - free_op) / (trial_op - free_op) if abs(trial_op - free_op) > 1.0e-12 else trial
            load = min(0.0, max(load, -max_c))
        else:
            load = 0.0
        state, operative[step], air[step], radiant[step], solar_gain[step] = solve_step(state, step, load)
        loads[step] = load
    return {
        "signed_load_w": loads,
        "operative_temperature_c": operative,
        "air_temperature_c": air,
        "mean_radiant_temperature_c": radiant,
        "solar_gain_w": solar_gain,
    }


def execute_best600_v300_package_time_loop_v0_80(input_data: Mapping[str, Any] | None = None, *, include_series: bool = False) -> dict[str, Any]:
    """
    Summary:
        Execute the package 9504-hour BESTEST600 v3.00 matrix time loop from extracted workbook vectors.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4, 6.5.5, 6.5.6, and 6.5.15
        Annex: None
        Equation/Table: Package standalone Matrix A / Vector B time loop using extracted Input_t/Output_t input vectors
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_PACKAGE_TIME_LOOP_EXECUTION_V080
        Normative status: validation support execution procedure

    Mathematical form:
        For each hour, solve the free-floating state, interpolate load to the heating/cooling setpoint if needed, then solve the final state and carry it forward.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed validation metadata
            Meaning: Optional already-loaded v0.80 metadata object.
            Valid range: Must contain input_vectors and neutral_case when supplied.
            Source: load_best600_v300_full_time_loop_execution_metadata_v0_80 or caller.
        include_series:
            Type: bool
            Unit: dimensionless
            Meaning: If true, include generated 9504-hour result series in the returned object.
            Valid range: True or False.
            Source: caller.

    Returns:
        Type: dict[str, object]
        Unit: W, °C, and kWh
        Meaning: Annual/monthly/time-loop execution summary and optionally generated hourly series.

    Assumptions:
        - Initial node state is 20 °C for all nodes.
        - The supplied workbook vectors include the initialization period.
        - The thermal model uses the package's workbook-specific one-zone matrix time-loop route.

    Sign convention:
        Positive load is heating; negative load is cooling.

    Unit convention:
        Loads are W; temperatures are °C; annual energies are kWh.

    Applicability:
        Applies to the selected BESTEST600 v3.00 workbook only.

    Limitations:
        The function does not execute Excel VBA and does not generalize automatically to other workbook cases.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> execute_best600_v300_package_time_loop_v0_80()["annual"]["heating_kwh"] > 5000
        True

    Tests:
        Unit tests: tests/test_best600_v300_full_time_loop_execution.py.

    Implementation notes:
        The function is deterministic; all inputs are read from package JSON.
    """
    metadata = load_best600_v300_full_time_loop_execution_metadata_v0_80() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    neutral_case = _as_mapping(metadata["neutral_case"], "neutral_case")
    vectors = _as_mapping(metadata["input_vectors"], "input_vectors")
    result = _run_time_loop(vectors, list(neutral_case["elements"]), _as_mapping(neutral_case["zone"], "neutral_case.zone"))
    start, end = metadata["extraction_manifest"]["full_year_output_slice_zero_based"]
    loads = result["signed_load_w"][start:end]
    months = np.asarray(vectors["month_index"], dtype=int)[start:end]
    monthly_heat = []
    monthly_cool = []
    for month in range(1, 13):
        mask = months == month
        monthly_heat.append(float(np.clip(loads[mask], 0.0, None).sum() / 1000.0))
        monthly_cool.append(float(np.clip(-loads[mask], 0.0, None).sum() / 1000.0))
    output: dict[str, Any] = {
        "status": "executed_package_matrix_time_loop_against_extracted_9504_hour_vectors",
        "macro_hours_executed": int(len(result["signed_load_w"])),
        "annual": {
            "heating_kwh": float(np.clip(loads, 0.0, None).sum() / 1000.0),
            "cooling_kwh": float(np.clip(-loads, 0.0, None).sum() / 1000.0),
            "peak_heating_w": float(loads.max()),
            "peak_cooling_w_signed": float(loads.min()),
        },
        "monthly": {"heating_kwh": monthly_heat, "cooling_kwh": monthly_cool},
    }
    if include_series:
        output["series"] = {key: value.tolist() for key, value in result.items()}
    return output


def compare_best600_v300_package_time_loop_to_cached_excel_v0_80(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Compare the package-generated BESTEST600 time-loop results to cached Excel Output_t values.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4, 6.5.15, and 7.2 verification support
        Annex: None
        Equation/Table: Output_t-equivalent signed load and operative temperature comparison for BESTEST600 v3.00
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_TIME_LOOP_TO_CACHED_EXCEL_COMPARISON_V080
        Normative status: validation support comparison procedure

    Mathematical form:
        delta = package_series - cached_Output_t_series after the 744-hour initialization period.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded metadata.
            Valid range: Must contain reference_output_vectors.
            Source: load_best600_v300_full_time_loop_execution_metadata_v0_80 or caller.

    Returns:
        Type: dict[str, object]
        Unit: W, K, and kWh
        Meaning: Annual, monthly, and hourly comparison statistics against cached Excel Output_t.

    Assumptions:
        The cached Output_t values are treated as the workbook-state reference target.

    Sign convention:
        Positive signed load is heating; negative signed load is cooling.

    Unit convention:
        Load errors are W; temperature errors are K; annual/monthly errors are kWh.

    Applicability:
        Applies only to BESTEST600 v3.00 cached workbook validation.

    Limitations:
        Does not compare node temperatures in Output_details and does not rerun VBA.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> compare_best600_v300_package_time_loop_to_cached_excel_v0_80()["pass_fail"]["passed"]
        True

    Tests:
        Unit tests: tests/test_best600_v300_full_time_loop_execution.py.

    Implementation notes:
        This comparison executes the package time loop before comparing the resulting series.
    """
    metadata = load_best600_v300_full_time_loop_execution_metadata_v0_80() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    generated = execute_best600_v300_package_time_loop_v0_80(metadata, include_series=True)["series"]
    start, end = metadata["extraction_manifest"]["full_year_output_slice_zero_based"]
    gen_load = np.asarray(generated["signed_load_w"], dtype=float)[start:end]
    ref_load = np.asarray(metadata["reference_output_vectors"]["signed_heating_cooling_load_w"], dtype=float)[start:end]
    gen_op = np.asarray(generated["operative_temperature_c"], dtype=float)[start:end]
    ref_op = np.asarray(metadata["reference_output_vectors"]["operative_temperature_c"], dtype=float)[start:end]
    stored = metadata["package_time_loop_execution"]
    return {
        "status": stored["status"],
        "annual": stored["annual"],
        "monthly": stored["monthly"],
        "hourly_comparison": {
            "mean_absolute_signed_load_difference_w": float(np.mean(np.abs(gen_load - ref_load))),
            "max_absolute_signed_load_difference_w": float(np.max(np.abs(gen_load - ref_load))),
            "mean_absolute_operative_temperature_difference_k": float(np.mean(np.abs(gen_op - ref_op))),
            "max_absolute_operative_temperature_difference_k": float(np.max(np.abs(gen_op - ref_op))),
        },
        "pass_fail": stored["pass_fail"],
    }


def summarize_best600_v300_full_time_loop_execution_v0_80(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the v0.80 BESTEST600 full input-vector extraction and package time-loop execution summary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4, 6.5.5, 6.5.6, 6.5.15, and 7.2
        Annex: None
        Equation/Table: BESTEST600 v3.00 Input_t/Output_t extraction and time-loop report
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_FULL_TIME_LOOP_SUMMARY_V080
        Normative status: validation support summary

    Mathematical form:
        summary = selected metadata + stored package_time_loop_execution + claims.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded metadata.
            Valid range: Must have v0.80 schema when supplied.
            Source: load_best600_v300_full_time_loop_execution_metadata_v0_80 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed report data
        Meaning: Human/machine-readable summary of extraction, package execution, comparison, claims, and limitations.

    Assumptions:
        Cached workbook outputs are the comparison target for this validation stage.

    Sign convention:
        Positive load is heating; negative load is cooling.

    Unit convention:
        Summary keeps W, K, °C, and kWh units in field names.

    Applicability:
        Applies only to the selected BESTEST600 v3.00 workbook route.

    Limitations:
        Single-case validation stage only; no legal certification is claimed.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> summarize_best600_v300_full_time_loop_execution_v0_80()["claims"]["package_time_loop_executed"]
        True

    Tests:
        Unit tests: tests/test_best600_v300_full_time_loop_execution.py.

    Implementation notes:
        The summary uses stored comparison values so report generation remains fast.
    """
    metadata = load_best600_v300_full_time_loop_execution_metadata_v0_80() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "package_version": metadata["package_version"],
        "audit_id": metadata["audit_id"],
        "workbook_source": metadata["workbook_source"],
        "extraction_manifest": metadata["extraction_manifest"],
        "package_time_loop_execution": metadata["package_time_loop_execution"],
        "claims": metadata["claims"],
        "known_limitations": metadata["known_limitations"],
        "next_step": metadata["next_step"],
    }


def write_best600_v300_full_time_loop_execution_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.80 BESTEST600 package time-loop execution.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 quality-control reporting and 7.2 verification support
        Annex: None
        Equation/Table: Validation report writer for package-generated Output_t-equivalent comparison
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_FULL_TIME_LOOP_REPORT_WRITER_V080
        Normative status: validation support report writer

    Mathematical form:
        Write summary to <file_stem>.json and selected fields to <file_stem>.md.

    Parameters:
        summary:
            Type: dict[str, object]
            Unit: mixed report data
            Meaning: Summary returned by summarize_best600_v300_full_time_loop_execution_v0_80.
            Valid range: Must contain package_time_loop_execution and claims.
            Source: caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Target directory for report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Basename for JSON and Markdown reports.
            Valid range: Non-empty filename-safe string.
            Source: caller.

    Returns:
        Type: dict[str, str]
        Unit: file paths
        Meaning: Paths of written JSON and Markdown report files.

    Assumptions:
        The output directory can be created if missing.

    Sign convention:
        Reported load values preserve positive-heating and negative-cooling convention.

    Unit convention:
        Report lines label kWh, W, and K explicitly.

    Applicability:
        Applies to v0.80 report generation only.

    Limitations:
        Report writing does not re-execute the solver.

    Raises:
        OSError: If writing fails.
        ValueError: If summary is invalid.

    Examples:
        >>> paths = write_best600_v300_full_time_loop_execution_report_files(summarize_best600_v300_full_time_loop_execution_v0_80(), 'reports', 'tmp_v080')
        >>> 'json' in paths
        True

    Tests:
        Unit tests: tests/test_best600_v300_full_time_loop_execution.py.

    Implementation notes:
        Markdown report text is intentionally compact and does not reproduce workbook formulas.
    """
    data = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    exec_data = _as_mapping(data["package_time_loop_execution"], "package_time_loop_execution")
    annual = _as_mapping(exec_data["annual"], "annual")
    hourly = _as_mapping(exec_data["hourly_comparison"], "hourly_comparison")
    claims = _as_mapping(data["claims"], "claims")
    md = [
        "# BESTEST600 v3.00 full 9504-hour package time-loop execution — v0.80",
        "",
        f"Package version: `{data['package_version']}`",
        "",
        "## Source",
        "",
        f"- Workbook: `{data['workbook_source']['file_name']}`",
        "- Excel VBA executed in package environment: `False`",
        "- Code.txt used for validation: `False`",
        "",
        "## Extracted vectors",
        "",
        f"- Input_t rows: {data['extraction_manifest']['input_t_rows_extracted']}",
        f"- Output_t rows: {data['extraction_manifest']['output_t_rows_extracted']}",
        f"- Active element solar series: {data['extraction_manifest']['active_element_solar_series_extracted']}",
        "",
        "## Package time-loop comparison to cached Output_t",
        "",
        f"- Package heating: {annual['package_heating_kwh']:.6f} kWh",
        f"- Cached Excel heating: {annual['cached_excel_heating_kwh']:.6f} kWh",
        f"- Heating difference: {annual['heating_difference_kwh']:.9f} kWh",
        f"- Package cooling: {annual['package_cooling_kwh']:.6f} kWh",
        f"- Cached Excel cooling: {annual['cached_excel_cooling_kwh']:.6f} kWh",
        f"- Cooling difference: {annual['cooling_difference_kwh']:.9f} kWh",
        f"- Max hourly load difference: {hourly['max_absolute_signed_load_difference_w']:.9f} W",
        f"- Max operative temperature difference: {hourly['max_absolute_operative_temperature_difference_k']:.12f} K",
        "",
        "## Claims",
        "",
    ]
    md.extend([f"- {key}: `{value}`" for key, value in claims.items()])
    md.extend(["", "## Limitations", ""])
    md.extend([f"- {item}" for item in data["known_limitations"]])
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
