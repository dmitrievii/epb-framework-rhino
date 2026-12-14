"""Global thermal-balance assembly helpers for ISO 52017-1 Formula (10)."""

from __future__ import annotations

from dataclasses import dataclass
from math import isfinite
from typing import Any

from .systems import solve_global_thermal_system_c


@dataclass(frozen=True)
class LinearTemperatureCoefficient:
    """
    Summary:
        Sparse coefficient term for one temperature unknown in the ISO 52017-1 Formula (10) system.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Table/Equation: Formula (10)
        Audit ID: EQ-52017-010

    Fields:
        unknown_index:
            Type: int
            Unit: count
            Meaning: Zero-based index of the temperature unknown in the Formula (10) vector.
            Required: yes
            Default: none
            Valid range: 0 <= unknown_index < number_of_internal_surfaces + 1
        coefficient:
            Type: float
            Unit: mixed linear coefficient
            Meaning: Coefficient multiplying the selected temperature unknown in one assembled row.
            Required: yes
            Default: none
            Valid range: finite real number
        source_audit_id:
            Type: str
            Unit: dimensionless
            Meaning: Audit identifier of the equation/procedure that generated this term.
            Required: yes
            Default: none
            Valid range: Non-empty audit identifier such as EQ-52017-003 or EQ-52017-004.
        description:
            Type: str
            Unit: dimensionless
            Meaning: Short non-copyrighted description of the coefficient origin.
            Required: yes
            Default: none
            Valid range: Non-empty string.

    Validation:
        - unknown_index is checked during global-system assembly.
        - coefficient shall be finite and is not unit-converted.

    Used by:
        - standard_core.global_balance.assemble_global_thermal_balance_system
        - standard_core.global_balance.node_equations_from_dense_matrix_c
    """

    unknown_index: int
    coefficient: float
    source_audit_id: str
    description: str


@dataclass(frozen=True)
class LinearNodeEquation:
    """
    Summary:
        Sparse linear row representing one rewritten node equation in ISO 52017-1 Formula (10).

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Table/Equation: Formula (10), assembled from Formulae (3), (4), (7), (8) or (9)
        Audit ID: EQ-52017-010

    Fields:
        row_index:
            Type: int
            Unit: count
            Meaning: Zero-based row index in the Formula (10) coefficient matrix.
            Required: yes
            Default: none
            Valid range: 0 <= row_index < number_of_internal_surfaces + 1
        node_label:
            Type: str
            Unit: dimensionless
            Meaning: Human-readable unknown/node label for this row.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        source_formula:
            Type: str
            Unit: dimensionless
            Meaning: Formula that produced the row after unknown/known separation.
            Required: yes
            Default: none
            Valid range: Formula (3), (4), (7), (8), (9), or documented application-specific row source.
        terms:
            Type: list[LinearTemperatureCoefficient]
            Unit: mixed linear coefficients
            Meaning: Sparse coefficient terms for this row.
            Required: yes
            Default: none
            Valid range: May be sparse but at least one non-zero term is expected for solvable rows.
        known_term:
            Type: float
            Unit: mixed known term
            Meaning: Right-hand-side known term Γ for this row after sign-consistent rearrangement.
            Required: yes
            Default: none
            Valid range: finite real number
        notes:
            Type: str
            Unit: dimensionless
            Meaning: Short implementation note for traceability.
            Required: yes
            Default: empty string
            Valid range: String.

    Validation:
        - row_index and all term indices are checked during assembly.
        - Duplicate terms for the same unknown are summed explicitly.

    Used by:
        - standard_core.global_balance.assemble_global_thermal_balance_system
        - standard_core.global_balance.solve_assembled_global_thermal_balance_c
    """

    row_index: int
    node_label: str
    source_formula: str
    terms: list[LinearTemperatureCoefficient]
    known_term: float
    notes: str = ""


@dataclass(frozen=True)
class GlobalThermalBalanceSystem:
    """
    Summary:
        Dense assembled ISO 52017-1 Formula (10) system for one calculation time interval.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Table/Equation: Formula (10)
        Audit ID: EQ-52017-010

    Fields:
        number_of_internal_surfaces:
            Type: int
            Unit: count
            Meaning: Number N of internal surfaces delimiting the internal air.
            Required: yes
            Default: none
            Valid range: >= 1
        unknown_labels:
            Type: list[str]
            Unit: dimensionless
            Meaning: Ordered labels for θis,1 ... θis,N and θint,a unknowns.
            Required: yes
            Default: none
            Valid range: Length N + 1.
        coefficient_matrix:
            Type: list[list[float]]
            Unit: mixed linear coefficients
            Meaning: Dense Π matrix assembled from sparse node-equation rows.
            Required: yes
            Default: none
            Valid range: Square finite matrix with dimension N + 1.
        known_terms:
            Type: list[float]
            Unit: mixed known terms
            Meaning: Γ vector assembled from the known terms of each row.
            Required: yes
            Default: none
            Valid range: Finite vector with length N + 1.
        row_source_formulas:
            Type: list[str]
            Unit: dimensionless
            Meaning: Source formula or documented row source for each assembled row.
            Required: yes
            Default: none
            Valid range: Length N + 1.
        row_notes:
            Type: list[str]
            Unit: dimensionless
            Meaning: Traceability notes for each assembled row.
            Required: yes
            Default: none
            Valid range: Length N + 1.

    Validation:
        - Matrix/vector dimensions are checked before the dataclass is created by assembly helpers.
        - The system is not assumed to be physically complete merely because it is numerically solvable.

    Used by:
        - standard_core.global_balance.calculate_global_thermal_balance_residuals_c
        - standard_core.global_balance.solve_assembled_global_thermal_balance_c
    """

    number_of_internal_surfaces: int
    unknown_labels: list[str]
    coefficient_matrix: list[list[float]]
    known_terms: list[float]
    row_source_formulas: list[str]
    row_notes: list[str]


@dataclass(frozen=True)
class GlobalThermalBalanceSolution:
    """
    Summary:
        Solution of an assembled ISO 52017-1 Formula (10) global thermal-balance system.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Table/Equation: Formula (10)
        Audit ID: EQ-52017-010

    Fields:
        unknown_labels:
            Type: list[str]
            Unit: dimensionless
            Meaning: Ordered labels of the solved temperature unknowns.
            Required: yes
            Default: none
            Valid range: Same order as the assembled system.
        temperatures_c:
            Type: list[float]
            Unit: degC
            Meaning: Solved internal-surface and internal-air temperatures.
            Required: yes
            Default: none
            Valid range: Finite real numbers if the system is well-posed.
        residuals:
            Type: list[float]
            Unit: mixed residual units
            Meaning: Row residuals Πθ minus Γ for the returned solution.
            Required: yes
            Default: none
            Valid range: Near zero for a numerically solved system.
        temperature_by_label:
            Type: dict[str, float]
            Unit: degC by label
            Meaning: Convenience mapping from unknown label to solved temperature.
            Required: yes
            Default: none
            Valid range: Same keys as unknown_labels.

    Validation:
        - residuals are computed after solving and are exposed for tests/reports.
        - No physical acceptance tolerance is inferred by this dataclass.

    Used by:
        - standard_core.global_balance.solve_assembled_global_thermal_balance_c
        - standard_core.runner_support.run_case_file
    """

    unknown_labels: list[str]
    temperatures_c: list[float]
    residuals: list[float]
    temperature_by_label: dict[str, float]


def temperature_unknown_labels(number_of_internal_surfaces: int) -> list[str]:
    """
    Summary:
        Create ordered temperature-unknown labels for ISO 52017-1 Formula (10).

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Annex: None
        Equation/Table: Formula (10)
        Audit ID: EQ-52017-010
        Normative status: normative

    Mathematical form:
        N -> [theta_is_1_c, ..., theta_is_N_c, theta_int_a_c]

    Parameters:
        number_of_internal_surfaces:
            Type: int
            Unit: count
            Meaning: Number N of internal surfaces bounding the building zone.
            Valid range: >= 1.
            Source: building-zone model or application standard

    Returns:
        Type: list[str]
        Unit: dimensionless
        Meaning: Ordered labels for the Formula (10) temperature vector.

    Assumptions:
        - Surface unknowns are ordered before the internal-air unknown.
        - Labels are package identifiers, not reproduced standard text.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - The suffix `_c` denotes Celsius temperature unknowns.

    Applicability:
        - Use when assembling or reporting Formula (10) systems.

    Limitations:
        - Does not classify whether a row came from Formula (3), (4), (7), (8) or (9).

    Raises:
        ValueError: If number_of_internal_surfaces is less than one.

    Examples:
        >>> temperature_unknown_labels(2)
        ['theta_is_1_c', 'theta_is_2_c', 'theta_int_a_c']

    Tests:
        Unit tests:
            - tests/test_global_balance_assembly.py::test_temperature_unknown_labels
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if number_of_internal_surfaces < 1:
        raise ValueError("number_of_internal_surfaces must be >= 1.")
    return [f"theta_is_{index}_c" for index in range(1, number_of_internal_surfaces + 1)] + ["theta_int_a_c"]


def assemble_global_thermal_balance_system(number_of_internal_surfaces: int, node_equations: list[LinearNodeEquation]) -> GlobalThermalBalanceSystem:
    """
    Summary:
        Assemble the dense Π matrix and Γ vector for ISO 52017-1 Formula (10) from sparse node equations.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Annex: None
        Equation/Table: Formula (10)
        Audit ID: EQ-52017-010
        Normative status: normative

    Mathematical form:
        sparse node rows -> coefficient_matrix Pi and known_terms Gamma

    Parameters:
        number_of_internal_surfaces:
            Type: int
            Unit: count
            Meaning: Number N of internal surfaces delimiting the internal air.
            Valid range: >= 1.
            Source: building-zone geometry or application standard
        node_equations:
            Type: list[LinearNodeEquation]
            Unit: dimensionless
            Meaning: Rewritten linear rows for surface and air unknowns.
            Valid range: Exactly N + 1 rows with unique row indices from 0 to N.
            Source: separated unknown/known terms from Formulae (3), (4), (7), (8) or (9)

    Returns:
        Type: GlobalThermalBalanceSystem
        Unit: dimensionless
        Meaning: Dense Formula (10) system ready for residual calculation or solving.

    Assumptions:
        - The caller has already linearized or discretized time-dependent operators for the current time interval.
        - Duplicate sparse terms for the same row and unknown are intentional and shall be summed.

    Sign convention:
        - Coefficients and known terms shall already follow the caller's sign-consistent rearrangement to Πθ = Γ.

    Unit convention:
        - Unknowns are Celsius temperatures; coefficient and known-term units remain row-specific and are not converted.

    Applicability:
        - Use for auditable assembly of the global surface/air temperature system at one hourly or subhourly step.

    Limitations:
        - Does not derive physical coefficients from construction layers, view factors, control laws or boundary conditions.

    Raises:
        ValueError: If dimensions, indices or numeric values are invalid.

    Examples:
        >>> eqs = node_equations_from_dense_matrix_c([[2.0, 0.0], [0.0, 4.0]], [40.0, 80.0])
        >>> assemble_global_thermal_balance_system(1, eqs).known_terms
        [40.0, 80.0]

    Tests:
        Unit tests:
            - tests/test_global_balance_assembly.py::test_assemble_system_from_sparse_rows
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    unknown_labels = temperature_unknown_labels(number_of_internal_surfaces)
    dimension = number_of_internal_surfaces + 1
    if len(node_equations) != dimension:
        raise ValueError("node_equations must contain exactly number_of_internal_surfaces + 1 rows.")
    seen_rows: set[int] = set()
    coefficient_matrix = [[0.0 for _ in range(dimension)] for _ in range(dimension)]
    known_terms = [0.0 for _ in range(dimension)]
    row_source_formulas = ["" for _ in range(dimension)]
    row_notes = ["" for _ in range(dimension)]
    for equation in node_equations:
        if equation.row_index < 0 or equation.row_index >= dimension:
            raise ValueError("node equation row_index is outside the Formula (10) system dimension.")
        if equation.row_index in seen_rows:
            raise ValueError("node equation row_index values must be unique.")
        seen_rows.add(equation.row_index)
        if not _is_finite_number(equation.known_term):
            raise ValueError("known_term values must be finite.")
        if not equation.terms:
            raise ValueError("each node equation shall contain at least one coefficient term.")
        for term in equation.terms:
            if term.unknown_index < 0 or term.unknown_index >= dimension:
                raise ValueError("coefficient term unknown_index is outside the Formula (10) system dimension.")
            if not _is_finite_number(term.coefficient):
                raise ValueError("coefficient values must be finite.")
            coefficient_matrix[equation.row_index][term.unknown_index] += float(term.coefficient)
        known_terms[equation.row_index] = float(equation.known_term)
        row_source_formulas[equation.row_index] = equation.source_formula
        row_notes[equation.row_index] = equation.notes
    return GlobalThermalBalanceSystem(
        number_of_internal_surfaces=number_of_internal_surfaces,
        unknown_labels=unknown_labels,
        coefficient_matrix=coefficient_matrix,
        known_terms=known_terms,
        row_source_formulas=row_source_formulas,
        row_notes=row_notes,
    )


def node_equations_from_dense_matrix_c(
    coefficient_matrix: list[list[float]],
    known_terms: list[float],
    row_source_formulas: list[str] | None = None,
    row_notes: list[str] | None = None,
) -> list[LinearNodeEquation]:
    """
    Summary:
        Convert a dense Formula (10) matrix representation into sparse auditable node-equation rows.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Annex: None
        Equation/Table: Formula (10)
        Audit ID: EQ-52017-010
        Normative status: normative

    Mathematical form:
        dense Pi and Gamma -> list of sparse row objects

    Parameters:
        coefficient_matrix:
            Type: list[list[float]]
            Unit: mixed linear coefficients
            Meaning: Dense coefficient matrix Π for the temperature unknowns.
            Valid range: Square finite matrix with dimension >= 2.
            Source: user input, application method, or a separately audited coefficient builder
        known_terms:
            Type: list[float]
            Unit: mixed known terms
            Meaning: Right-hand-side vector Γ.
            Valid range: Finite vector with the same length as coefficient_matrix.
            Source: user input, application method, or a separately audited coefficient builder
        row_source_formulas:
            Type: list[str] | None
            Unit: dimensionless
            Meaning: Optional row source labels.
            Valid range: None or list with the same length as known_terms.
            Source: traceability metadata
        row_notes:
            Type: list[str] | None
            Unit: dimensionless
            Meaning: Optional row comments.
            Valid range: None or list with the same length as known_terms.
            Source: traceability metadata

    Returns:
        Type: list[LinearNodeEquation]
        Unit: dimensionless
        Meaning: Sparse node equations preserving dense matrix values and row metadata.

    Assumptions:
        - The dense matrix has already been assembled consistently with the selected numerical technique.
        - Zero coefficients are omitted from sparse terms.

    Sign convention:
        - The matrix shall already follow Πθ = Γ.

    Unit convention:
        - The suffix `_c` in the function name indicates that the unknown vector is Celsius temperatures.

    Applicability:
        - Use to load externally assembled Formula (10) systems through the package runner without hiding coefficient data.

    Limitations:
        - Does not determine whether the dense matrix is physically meaningful or numerically well-conditioned.

    Raises:
        ValueError: If matrix/vector dimensions or metadata lengths are invalid.

    Examples:
        >>> rows = node_equations_from_dense_matrix_c([[2.0, 0.0], [0.0, 4.0]], [40.0, 80.0])
        >>> rows[0].terms[0].coefficient
        2.0

    Tests:
        Unit tests:
            - tests/test_global_balance_assembly.py::test_dense_matrix_conversion_omits_zero_terms
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    dimension = len(known_terms)
    _validate_dense_matrix_dimensions(coefficient_matrix, known_terms)
    if row_source_formulas is not None and len(row_source_formulas) != dimension:
        raise ValueError("row_source_formulas must be None or have the same length as known_terms.")
    if row_notes is not None and len(row_notes) != dimension:
        raise ValueError("row_notes must be None or have the same length as known_terms.")
    equations: list[LinearNodeEquation] = []
    for row_index, row in enumerate(coefficient_matrix):
        terms = [
            LinearTemperatureCoefficient(
                unknown_index=column_index,
                coefficient=float(coefficient),
                source_audit_id="EQ-52017-010",
                description="Dense Formula (10) coefficient supplied by caller.",
            )
            for column_index, coefficient in enumerate(row)
            if float(coefficient) != 0.0
        ]
        equations.append(
            LinearNodeEquation(
                row_index=row_index,
                node_label=f"row_{row_index}",
                source_formula=(row_source_formulas[row_index] if row_source_formulas is not None else "Formula (10) dense row"),
                terms=terms,
                known_term=float(known_terms[row_index]),
                notes=(row_notes[row_index] if row_notes is not None else "Dense row converted to sparse audit row."),
            )
        )
    return equations


def calculate_global_thermal_balance_residuals_c(system: GlobalThermalBalanceSystem, temperatures_c: list[float]) -> list[float]:
    """
    Summary:
        Calculate row residuals for an assembled ISO 52017-1 Formula (10) global thermal-balance system.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Annex: None
        Equation/Table: Formula (10)
        Audit ID: EQ-52017-010
        Normative status: normative

    Mathematical form:
        residual = Pi * theta - Gamma

    Parameters:
        system:
            Type: GlobalThermalBalanceSystem
            Unit: dimensionless
            Meaning: Assembled Formula (10) system.
            Valid range: Square matrix and matching known vector.
            Source: standard_core.global_balance.assemble_global_thermal_balance_system
        temperatures_c:
            Type: list[float]
            Unit: degC
            Meaning: Candidate temperature vector ordered as system.unknown_labels.
            Valid range: Finite vector with length N + 1.
            Source: solver output or caller-provided candidate state

    Returns:
        Type: list[float]
        Unit: mixed residual units
        Meaning: Residual vector Πθ − Γ.

    Assumptions:
        - The system matrix and known terms have already been validated.
        - Residual magnitudes are interpreted by caller-defined tolerances.

    Sign convention:
        - Positive residual means the left-hand side exceeds Γ in the assembled row convention.

    Unit convention:
        - Temperatures are Celsius; row residual units depend on row coefficients.

    Applicability:
        - Use for solver verification, regression tests and transparent case reporting.

    Limitations:
        - Does not normalize residuals or apply acceptance criteria.

    Raises:
        ValueError: If the temperature vector length or values are invalid.

    Examples:
        >>> rows = node_equations_from_dense_matrix_c([[2.0, 0.0], [0.0, 4.0]], [40.0, 80.0])
        >>> sys = assemble_global_thermal_balance_system(1, rows)
        >>> calculate_global_thermal_balance_residuals_c(sys, [20.0, 20.0])
        [0.0, 0.0]

    Tests:
        Unit tests:
            - tests/test_global_balance_assembly.py::test_global_balance_residuals_are_exposed
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    dimension = system.number_of_internal_surfaces + 1
    if len(temperatures_c) != dimension:
        raise ValueError("temperatures_c must have length number_of_internal_surfaces + 1.")
    if any(not _is_finite_number(value) for value in temperatures_c):
        raise ValueError("temperature values must be finite.")
    return [
        sum(coefficient * float(temperatures_c[column_index]) for column_index, coefficient in enumerate(row)) - system.known_terms[row_index]
        for row_index, row in enumerate(system.coefficient_matrix)
    ]


def solve_assembled_global_thermal_balance_c(system: GlobalThermalBalanceSystem) -> GlobalThermalBalanceSolution:
    """
    Summary:
        Solve an assembled ISO 52017-1 Formula (10) global thermal-balance system and expose residuals.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Annex: None
        Equation/Table: Formula (10)
        Audit ID: EQ-52017-010
        Normative status: normative

    Mathematical form:
        theta = solve(Pi, Gamma); residual = Pi * theta - Gamma

    Parameters:
        system:
            Type: GlobalThermalBalanceSystem
            Unit: dimensionless
            Meaning: Dense assembled Formula (10) system.
            Valid range: Non-singular finite square matrix with matching known vector.
            Source: standard_core.global_balance.assemble_global_thermal_balance_system

    Returns:
        Type: GlobalThermalBalanceSolution
        Unit: dimensionless
        Meaning: Solved temperatures, residuals, and label mapping.

    Assumptions:
        - The selected numerical technique has produced a linear system for the current time interval.
        - The system can be solved without additional control iterations.

    Sign convention:
        - Sign convention is inherited from the assembled Πθ = Γ system.

    Unit convention:
        - Returned temperatures are Celsius values.

    Applicability:
        - Use after assembling Formula (10) coefficients from already audited or externally supplied row terms.

    Limitations:
        - Does not assemble row terms from construction layers, solar distribution, long-wave radiosity or HVAC control logic.

    Raises:
        ValueError: If the system matrix is singular or dimensionally invalid.

    Examples:
        >>> rows = node_equations_from_dense_matrix_c([[2.0, 0.0], [0.0, 4.0]], [40.0, 80.0])
        >>> sys = assemble_global_thermal_balance_system(1, rows)
        >>> solve_assembled_global_thermal_balance_c(sys).temperatures_c
        [20.0, 20.0]

    Tests:
        Unit tests:
            - tests/test_global_balance_assembly.py::test_solve_assembled_global_balance_returns_labeled_solution
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_dense_matrix_dimensions(system.coefficient_matrix, system.known_terms)
    expected_labels = temperature_unknown_labels(system.number_of_internal_surfaces)
    if system.unknown_labels != expected_labels:
        raise ValueError("system.unknown_labels are inconsistent with number_of_internal_surfaces.")
    temperatures_c = solve_global_thermal_system_c(system.coefficient_matrix, system.known_terms)
    residuals = calculate_global_thermal_balance_residuals_c(system, temperatures_c)
    return GlobalThermalBalanceSolution(
        unknown_labels=system.unknown_labels,
        temperatures_c=temperatures_c,
        residuals=residuals,
        temperature_by_label=dict(zip(system.unknown_labels, temperatures_c)),
    )


def global_balance_system_to_dict(system: GlobalThermalBalanceSystem) -> dict[str, Any]:
    """
    Summary:
        Convert an assembled ISO 52017-1 Formula (10) system into JSON-serializable report data.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4 and 7.1
        Annex: None
        Equation/Table: Formula (10) and calculation report requirement
        Audit ID: EQ-52017-010; CL-52017-026
        Normative status: normative

    Mathematical form:
        GlobalThermalBalanceSystem -> dictionary representation

    Parameters:
        system:
            Type: GlobalThermalBalanceSystem
            Unit: dimensionless
            Meaning: Assembled Formula (10) system.
            Valid range: Dataclass produced by assemble_global_thermal_balance_system.
            Source: package runtime

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable data for reports and runner outputs.

    Assumptions:
        - The system has already been validated by the assembler.
        - The dictionary is for traceability/reporting, not for legal certification.

    Sign convention:
        - Preserves the sign convention of the assembled matrix.

    Unit convention:
        - Matrix and vector units remain row-specific and are not converted.

    Applicability:
        - Use in run_case.py outputs and audit reports.

    Limitations:
        - Does not include the original standard text or detailed derivation of row coefficients.

    Raises:
        ValueError: If the system dimensions are invalid.

    Examples:
        >>> rows = node_equations_from_dense_matrix_c([[2.0, 0.0], [0.0, 4.0]], [40.0, 80.0])
        >>> sys = assemble_global_thermal_balance_system(1, rows)
        >>> global_balance_system_to_dict(sys)['unknown_labels']
        ['theta_is_1_c', 'theta_int_a_c']

    Tests:
        Unit tests:
            - tests/test_global_balance_assembly.py::test_global_balance_system_to_dict
        Validation cases:
            - VAL-52017-001 remains external-reference-required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _validate_dense_matrix_dimensions(system.coefficient_matrix, system.known_terms)
    return {
        "number_of_internal_surfaces": system.number_of_internal_surfaces,
        "unknown_labels": list(system.unknown_labels),
        "coefficient_matrix": [list(row) for row in system.coefficient_matrix],
        "known_terms": list(system.known_terms),
        "row_source_formulas": list(system.row_source_formulas),
        "row_notes": list(system.row_notes),
    }


def _validate_dense_matrix_dimensions(coefficient_matrix: list[list[float]], known_terms: list[float]) -> None:
    dimension = len(known_terms)
    if dimension < 2:
        raise ValueError("Formula (10) systems require at least one surface unknown and one air unknown.")
    if len(coefficient_matrix) != dimension:
        raise ValueError("coefficient_matrix row count must match known_terms length.")
    for row in coefficient_matrix:
        if len(row) != dimension:
            raise ValueError("coefficient_matrix must be square.")
        if any(not _is_finite_number(value) for value in row):
            raise ValueError("coefficient_matrix values must be finite.")
    if any(not _is_finite_number(value) for value in known_terms):
        raise ValueError("known_terms values must be finite.")


def _is_finite_number(value: object) -> bool:
    return isinstance(value, (int, float)) and isfinite(float(value))
