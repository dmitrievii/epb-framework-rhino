import pytest

from standard_core.global_balance import (
    LinearNodeEquation,
    LinearTemperatureCoefficient,
    assemble_global_thermal_balance_system,
    calculate_global_thermal_balance_residuals_c,
    global_balance_system_to_dict,
    node_equations_from_dense_matrix_c,
    solve_assembled_global_thermal_balance_c,
    temperature_unknown_labels,
)


def test_temperature_unknown_labels():
    assert temperature_unknown_labels(2) == ["theta_is_1_c", "theta_is_2_c", "theta_int_a_c"]
    with pytest.raises(ValueError):
        temperature_unknown_labels(0)


def test_assemble_system_from_sparse_rows():
    equations = [
        LinearNodeEquation(
            row_index=0,
            node_label="surface_1",
            source_formula="Formula (4)",
            terms=[LinearTemperatureCoefficient(0, 2.0, "EQ-52017-004", "surface balance coefficient")],
            known_term=40.0,
        ),
        LinearNodeEquation(
            row_index=1,
            node_label="internal_air",
            source_formula="Formula (3)",
            terms=[LinearTemperatureCoefficient(1, 4.0, "EQ-52017-003", "air balance coefficient")],
            known_term=80.0,
        ),
    ]
    system = assemble_global_thermal_balance_system(1, equations)
    assert system.coefficient_matrix == [[2.0, 0.0], [0.0, 4.0]]
    assert system.known_terms == [40.0, 80.0]
    assert system.row_source_formulas == ["Formula (4)", "Formula (3)"]


def test_dense_matrix_conversion_omits_zero_terms():
    rows = node_equations_from_dense_matrix_c([[2.0, 0.0], [1.0, 4.0]], [40.0, 100.0])
    assert len(rows[0].terms) == 1
    assert len(rows[1].terms) == 2
    assert rows[0].terms[0].unknown_index == 0


def test_solve_assembled_global_balance_returns_labeled_solution():
    rows = node_equations_from_dense_matrix_c(
        [[2.0, 0.0, 0.0], [0.0, 4.0, 0.0], [0.0, 0.0, 5.0]],
        [40.0, 80.0, 100.0],
        ["Formula (4)", "Formula (4)", "Formula (3)"],
    )
    system = assemble_global_thermal_balance_system(2, rows)
    solution = solve_assembled_global_thermal_balance_c(system)
    assert solution.temperatures_c == pytest.approx([20.0, 20.0, 20.0])
    assert solution.temperature_by_label["theta_int_a_c"] == pytest.approx(20.0)
    assert max(abs(value) for value in solution.residuals) < 1e-12


def test_global_balance_residuals_are_exposed():
    rows = node_equations_from_dense_matrix_c([[2.0, 0.0], [0.0, 4.0]], [40.0, 80.0])
    system = assemble_global_thermal_balance_system(1, rows)
    assert calculate_global_thermal_balance_residuals_c(system, [20.0, 19.0]) == pytest.approx([0.0, -4.0])


def test_global_balance_system_to_dict():
    rows = node_equations_from_dense_matrix_c([[2.0, 0.0], [0.0, 4.0]], [40.0, 80.0])
    system = assemble_global_thermal_balance_system(1, rows)
    data = global_balance_system_to_dict(system)
    assert data["unknown_labels"] == ["theta_is_1_c", "theta_int_a_c"]
    assert data["coefficient_matrix"] == [[2.0, 0.0], [0.0, 4.0]]


def test_global_balance_assembly_rejects_invalid_dimensions_and_singular_solve():
    with pytest.raises(ValueError):
        node_equations_from_dense_matrix_c([[1.0, 2.0]], [1.0])
    rows = node_equations_from_dense_matrix_c([[1.0, 1.0], [2.0, 2.0]], [1.0, 2.0])
    system = assemble_global_thermal_balance_system(1, rows)
    with pytest.raises(ValueError):
        solve_assembled_global_thermal_balance_c(system)


def test_duplicate_sparse_terms_are_summed_explicitly():
    equations = [
        LinearNodeEquation(
            row_index=0,
            node_label="surface_1",
            source_formula="Formula (4)",
            terms=[
                LinearTemperatureCoefficient(0, 1.0, "EQ-52017-004", "first part"),
                LinearTemperatureCoefficient(0, 1.0, "EQ-52017-004", "second part"),
            ],
            known_term=40.0,
        ),
        LinearNodeEquation(
            row_index=1,
            node_label="internal_air",
            source_formula="Formula (3)",
            terms=[LinearTemperatureCoefficient(1, 4.0, "EQ-52017-003", "air term")],
            known_term=80.0,
        ),
    ]
    system = assemble_global_thermal_balance_system(1, equations)
    assert system.coefficient_matrix[0][0] == 2.0
