import pytest

from standard_core.solver import check_property_convergence


def test_check_property_convergence_passes_for_small_changes():
    result = check_property_convergence(
        {"g_value": 0.350, "tau_v": 0.420},
        {"g_value": 0.360, "tau_v": 0.445},
    )
    assert result["converged"] is True
    assert result["max_absolute_change_same_unit"] == pytest.approx(0.025)
    assert result["property_count"] == 2


def test_check_property_convergence_fails_for_large_change():
    result = check_property_convergence(
        {"u_value": 1.20, "g_value": 0.40},
        {"u_value": 1.25, "g_value": 0.42},
    )
    assert result["converged"] is False
    assert result["max_absolute_change_same_unit"] == pytest.approx(0.05)
    assert [row for row in result["property_changes"] if row["property_id"] == "u_value"][0]["converged"] is False


def test_check_property_convergence_boundary_equal_tolerance_passes():
    result = check_property_convergence([1.00, 2.00], [1.03, 1.97], convergence_tolerance_same_unit=0.03)
    assert result["converged"] is True
    assert result["max_absolute_change_same_unit"] == pytest.approx(0.03)


def test_check_property_convergence_preserves_signed_change():
    result = check_property_convergence({"property_a": 10.0}, {"property_a": 9.98})
    change = result["property_changes"][0]
    assert change["signed_change_same_unit"] == pytest.approx(-0.02)
    assert change["absolute_change_same_unit"] == pytest.approx(0.02)
    assert result["converged"] is True


def test_check_property_convergence_rejects_identifier_mismatch():
    with pytest.raises(ValueError, match="identifiers must match"):
        check_property_convergence({"g_value": 0.4}, {"tau_v": 0.4})


def test_check_property_convergence_rejects_negative_tolerance():
    with pytest.raises(ValueError, match="non-negative"):
        check_property_convergence({"g_value": 0.4}, {"g_value": 0.4}, convergence_tolerance_same_unit=-0.01)
