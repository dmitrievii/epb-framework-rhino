from standard_core.equations import implemented_equation_ids


def test_all_equation_ids_are_registered_in_v0_2():
    ids = implemented_equation_ids()
    assert len(ids) == 34
    assert ids[0] == "EQ-52017-001"
    assert ids[-1] == "EQ-52017-034"
    assert len(set(ids)) == 34
