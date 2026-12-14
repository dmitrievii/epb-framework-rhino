from __future__ import annotations

import inspect
import importlib
import pkgutil

import standard_core

REQUIRED_FUNCTION_SECTIONS = [
    "Summary:",
    "Standard reference:",
    "Parameters:",
    "Returns:",
    "Assumptions:",
    "Sign convention:",
    "Unit convention:",
    "Applicability:",
    "Limitations:",
    "Raises:",
    "Examples:",
    "Tests:",
    "Implementation notes:",
]

REQUIRED_DATACLASS_SECTIONS = [
    "Summary:",
    "Standard reference:",
    "Fields:",
    "Validation:",
    "Used by:",
]


def test_public_api_docstrings_have_required_sections():
    failures = []
    for module_info in pkgutil.walk_packages(standard_core.__path__, prefix="standard_core."):
        module = importlib.import_module(module_info.name)
        for name, obj in inspect.getmembers(module):
            if name.startswith("_"):
                continue
            if inspect.isfunction(obj) and obj.__module__ == module.__name__:
                doc = inspect.getdoc(obj) or ""
                missing = [section for section in REQUIRED_FUNCTION_SECTIONS if section not in doc]
                if missing:
                    failures.append((f"{module.__name__}.{name}", missing))
            elif inspect.isclass(obj) and obj.__module__ == module.__name__:
                doc = inspect.getdoc(obj) or ""
                required = REQUIRED_DATACLASS_SECTIONS if hasattr(obj, "__dataclass_fields__") else REQUIRED_FUNCTION_SECTIONS
                missing = [section for section in required if section not in doc]
                if missing:
                    failures.append((f"{module.__name__}.{name}", missing))
    assert failures == []
