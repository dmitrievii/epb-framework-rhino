# Docstring API generation plan

Every public calculation function added after v0.1 must carry the required structured audit docstring. `tests/test_docstrings.py` fails on any public function/class/dataclass missing mandatory sections.

Planned sequence:

1. source-close one formula/table row;
2. add one small public function or audited data lookup;
3. add its exact standard reference and audit ID to the docstring;
4. add normal, boundary and unit/sign tests;
5. update `implementation_map.csv`;
6. only then change the row from `not_yet_implemented` to an implemented status.
