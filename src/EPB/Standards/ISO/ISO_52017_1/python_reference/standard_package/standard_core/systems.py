"""Generic equation-system utilities for ISO 52017-1 Formula (10)."""

from __future__ import annotations


def solve_global_thermal_system_c(coefficient_matrix: list[list[float]], known_terms: list[float]) -> list[float]:
    """
    Summary:
        Solve the generic linear temperature equation system represented by ISO 52017-1 Formula (10).

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.4
        Annex: None
        Equation/Table: Formula (10)
        Audit ID: EQ-52017-010
        Normative status: normative

    Mathematical form:
        Pi * theta = Gamma

    Parameters:
        coefficient_matrix:
            Type: list[list[float]]
            Unit: mixed coefficients
            Meaning: Matrix of coefficients of unknown temperatures, corresponding to Pi terms.
            Valid range: square non-singular matrix.
            Source: assembled from Formulae (3), (4), (7), (8) and (9) by the caller
        known_terms:
            Type: list[float]
            Unit: mixed known terms
            Meaning: Right-hand-side vector of known terms, corresponding to Gamma terms.
            Valid range: same length as coefficient_matrix.
            Source: assembled by the caller

    Returns:
        Type: list[float]
        Unit: degC
        Meaning: Unknown temperature vector, including internal-surface and internal-air temperatures.

    Assumptions:
        - The caller has already assembled coefficients consistently with the selected numerical technique.
        - The matrix is linear for the current time interval.

    Sign convention:
        - Sign convention is embedded in the supplied coefficient matrix and known-term vector.

    Unit convention:
        - Unknowns are interpreted as Celsius temperatures; coefficients carry the required units externally.

    Applicability:
        - Applicable as the generic linear solver for Formula (10) after coefficient assembly.

    Limitations:
        - Does not assemble Pi or Gamma coefficients from building geometry or time-discretized balances.

    Raises:
        ValueError: If matrix dimensions are invalid or the system is singular.

    Examples:
        >>> solve_global_thermal_system_c([[2.0, 0.0], [0.0, 4.0]], [10.0, 12.0])
        [5.0, 3.0]

    Tests:
        Unit tests:
            - tests/test_balance_equations.py::test_solve_global_thermal_system
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _solve_linear_system(coefficient_matrix, known_terms)


def _solve_linear_system(matrix: list[list[float]], rhs: list[float]) -> list[float]:
    n = len(rhs)
    if n == 0:
        raise ValueError("known_terms must not be empty.")
    if len(matrix) != n or any(len(row) != n for row in matrix):
        raise ValueError("coefficient_matrix must be square and match known_terms length.")
    a = [list(row) + [rhs_value] for row, rhs_value in zip(matrix, rhs)]
    for col in range(n):
        pivot = max(range(col, n), key=lambda row: abs(a[row][col]))
        if abs(a[pivot][col]) < 1e-14:
            raise ValueError("linear system is singular.")
        if pivot != col:
            a[col], a[pivot] = a[pivot], a[col]
        pivot_value = a[col][col]
        for j in range(col, n + 1):
            a[col][j] /= pivot_value
        for row in range(n):
            if row == col:
                continue
            factor = a[row][col]
            for j in range(col, n + 1):
                a[row][j] -= factor * a[col][j]
    return [a[row][n] for row in range(n)]
