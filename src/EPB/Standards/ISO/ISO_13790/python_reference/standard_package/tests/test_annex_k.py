from iso13790.annex_k import (
    ANNEX_K_FLOWCHARTS,
    cooling_flowchart_balance_terms,
    find_flowchart,
    flowcharts_by_mode,
    heating_flowchart_balance_terms,
    run_annex_k_self_checks,
    system_flow_accounting_requirements,
)


def test_annex_k_flowchart_inventory():
    assert len(ANNEX_K_FLOWCHARTS) == 6
    assert len(flowcharts_by_mode("heating")) == 4
    assert len(flowcharts_by_mode("cooling")) == 2
    assert find_flowchart("K.1").part == "building"
    assert find_flowchart("K.6").part == "system"


def test_heating_flowchart_balance_terms():
    terms = heating_flowchart_balance_terms(q_ht=100.0, q_gn=40.0, eta_h_gn=0.75)
    assert terms["utilized_gains"] == 30.0
    assert terms["non_utilized_gains_equal_extra_heat_transfer"] == 10.0
    assert terms["q_h_nd_continuous"] == 70.0


def test_cooling_flowchart_balance_terms():
    terms = cooling_flowchart_balance_terms(q_ht=70.0, q_gn=100.0, eta_c_ls=0.6)
    assert terms["utilized_heat_transfer"] == 42.0
    assert terms["non_utilized_heat_transfer"] == 28.0
    assert terms["q_c_nd_continuous"] == 58.0


def test_system_accounting_requirements():
    heating = system_flow_accounting_requirements("heating")
    cooling = system_flow_accounting_requirements("cooling")
    assert "count delivered energy separately per carrier" in heating
    assert any("warm-side" in item for item in cooling)


def test_annex_k_self_checks_pass():
    result = run_annex_k_self_checks()
    assert result["all_checks_pass"] is True
    assert result["implemented_annex_k_equation_count"] == 0
    assert result["implemented_annex_k_table_count"] == 0
