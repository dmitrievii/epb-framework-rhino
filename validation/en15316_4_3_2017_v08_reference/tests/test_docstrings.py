from __future__ import annotations
import ast
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
FUNC=["Summary:","Standard reference:","Parameters:","Returns:","Assumptions:","Sign convention:","Unit convention:","Applicability:","Limitations:","Raises:","Examples:","Tests:","Implementation notes:"]
DATA=["Summary:","Standard reference:","Fields:","Validation:","Used by:"]

def test_public_api_docstrings_have_required_sections():
    missing=[]; checked=0
    for path in sorted((ROOT/"standard_core").glob("*.py")):
        tree=ast.parse(path.read_text(encoding="utf-8"),filename=str(path))
        for node in tree.body:
            if isinstance(node,(ast.FunctionDef,ast.AsyncFunctionDef)) and not node.name.startswith("_"):
                checked+=1; doc=ast.get_docstring(node) or ""; absent=[s for s in FUNC if s not in doc]
                if absent: missing.append((path.name,node.name,absent))
            elif isinstance(node,ast.ClassDef) and not node.name.startswith("_"):
                checked+=1; doc=ast.get_docstring(node) or ""; is_data=any(isinstance(d,ast.Name) and d.id=="dataclass" for d in node.decorator_list); req=DATA if is_data else FUNC; absent=[s for s in req if s not in doc]
                if absent: missing.append((path.name,node.name,absent))
    assert checked>=1
    assert missing==[]
