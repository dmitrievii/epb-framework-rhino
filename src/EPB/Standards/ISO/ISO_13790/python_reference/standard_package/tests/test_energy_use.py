from __future__ import annotations

import pytest

from iso13790.energy_use import (
    EnergyAccountingTable14,
    ISO13790EnergyUseValueError,
    TABLE_14_ACCOUNTING_ENERGY_USES,
    auxiliary_energy_use_with_operation_period_mj,
    eq_73_annual_cooling_need_per_zone_mj,
    eq_73_annual_heating_need_per_zone_mj,
    eq_74_annual_cooling_need_per_system_combination_mj,
    eq_74_annual_heating_need_per_system_combination_mj,
    eq_75_cooling_system_energy_use_mj,
    eq_75_heating_system_energy_use_mj,
    eq_75_system_energy_use_mj,
    eq_76_annual_energy_use_central_pre_heating_mj,
    eq_77_annual_energy_use_central_pre_cooling_mj,
    eq_78_split_heating_need_preferential_mj,
    merge_table14_accounting_tables,
    option_a_system_thermal_loss_mj,
    option_b_system_energy_use_mj,
    run_clause_14_self_checks,
    seasonal_energy_use_from_fixed_to_actual_season_mj,
)


def test_eq_73_annual_zone_sums():
    assert eq_73_annual_heating_need_per_zone_mj([100.0, 0.0, 50.0]) == pytest.approx(150.0)
    assert eq_73_annual_cooling_need_per_zone_mj([1.0, 2.0, 3.0]) == pytest.approx(6.0)


def test_eq_74_system_combination_sums():
    assert eq_74_annual_heating_need_per_system_combination_mj([100.0, 200.0]) == pytest.approx(300.0)
    assert eq_74_annual_cooling_need_per_system_combination_mj([10.0, 20.0, 30.0]) == pytest.approx(60.0)


def test_eq_75_system_energy_use_from_efficiency():
    assert eq_75_system_energy_use_mj(100.0, 0.8) == pytest.approx(125.0)
    assert eq_75_heating_system_energy_use_mj(100.0, 0.8) == pytest.approx(125.0)
    assert eq_75_cooling_system_energy_use_mj(100.0, 2.5) == pytest.approx(40.0)


def test_eq_76_77_central_pre_heat_and_pre_cool():
    assert eq_76_annual_energy_use_central_pre_heating_mj([100.0, 100.0], [1.0, 0.5], 0.75) == pytest.approx(200.0)
    assert eq_77_annual_energy_use_central_pre_cooling_mj([90.0, 90.0], [0.25, 1.0], 3.0) == pytest.approx(37.5)


def test_eq_78_preferential_heating_split():
    preferred, non_preferred = eq_78_split_heating_need_preferential_mj(1000.0, 0.65)
    assert preferred == pytest.approx(650.0)
    assert non_preferred == pytest.approx(350.0)


def test_clause_14_option_helpers_and_seasonal_helper():
    assert option_a_system_thermal_loss_mj(130.0, 100.0) == pytest.approx(30.0)
    assert option_b_system_energy_use_mj(100.0, 25.0, 5.0) == pytest.approx(130.0)
    assert auxiliary_energy_use_with_operation_period_mj([10.0, 20.0, 30.0], [0.0, 0.5, 1.0]) == pytest.approx(40.0)
    assert seasonal_energy_use_from_fixed_to_actual_season_mj(1000.0, 180.0, 240.0, 0.75) == pytest.approx(1000.0)


def test_table_14_registry_and_sparse_table():
    assert "electricity" in TABLE_14_ACCOUNTING_ENERGY_USES["energy_carrier_columns_examples"]
    assert "energy_use_for_ventilation_fans_and_controls" in TABLE_14_ACCOUNTING_ENERGY_USES["use_of_energy_rows"]

    table = EnergyAccountingTable14(result_scope="cluster_A")
    table.set_value("energy_needs_for_heating", "gas", 100.0)
    table.set_value("heating_system_energy_use", "gas", 125.0)
    table.set_value("auxiliary_energy_use_for_heating", "electricity", 5.0)
    assert table.get_value("energy_needs_for_heating", "gas") == pytest.approx(100.0)
    assert table.row_total_mj("auxiliary_energy_use_for_heating") == pytest.approx(5.0)
    assert table.carrier_total_mj("gas") == pytest.approx(225.0)


def test_table_14_merge():
    table_a = EnergyAccountingTable14(result_scope="cluster_A")
    table_b = EnergyAccountingTable14(result_scope="cluster_B")
    table_a.set_value("energy_needs_for_heating", "gas", 100.0)
    table_b.set_value("energy_needs_for_heating", "gas", 50.0)
    merged = merge_table14_accounting_tables("whole_building", [table_a, table_b])
    assert merged.get_value("energy_needs_for_heating", "gas") == pytest.approx(150.0)


def test_invalid_inputs_are_rejected():
    with pytest.raises(ISO13790EnergyUseValueError):
        eq_73_annual_heating_need_per_zone_mj([])
    with pytest.raises(ISO13790EnergyUseValueError):
        eq_75_system_energy_use_mj(100.0, 0.0)
    with pytest.raises(ISO13790EnergyUseValueError):
        eq_76_annual_energy_use_central_pre_heating_mj([100.0], [1.2], 0.75)
    with pytest.raises(ISO13790EnergyUseValueError):
        eq_78_split_heating_need_preferential_mj(100.0, -0.1)
    with pytest.raises(ISO13790EnergyUseValueError):
        EnergyAccountingTable14(result_scope="x").set_value("unknown", "gas", 1.0)


def test_clause_14_self_checks_pass():
    result = run_clause_14_self_checks()
    assert result["all_checks_pass"]
    assert result["implemented_clause_14_equation_count"] == 6
    assert result["implemented_clause_14_table_count"] == 1
