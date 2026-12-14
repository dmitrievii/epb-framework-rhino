from __future__ import annotations

import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []


def scan_csharp(path: Path) -> None:
    text = path.read_text(encoding='utf-8')
    stack: list[tuple[str, int]] = []
    i = 0
    line = 1
    state = 'code'
    while i < len(text):
        c = text[i]
        n = text[i + 1] if i + 1 < len(text) else ''
        if c == '\n':
            line += 1
        if state == 'code':
            if c == '/' and n == '/':
                state = 'line_comment'; i += 2; continue
            if c == '/' and n == '*':
                state = 'block_comment'; i += 2; continue
            if c == '@' and n == '"':
                state = 'verbatim_string'; i += 2; continue
            if c == '"':
                state = 'string'; i += 1; continue
            if c == "'":
                state = 'char'; i += 1; continue
            if c in '({[':
                stack.append((c, line))
            elif c in ')}]':
                expected = {')': '(', '}': '{', ']': '['}[c]
                if not stack or stack[-1][0] != expected:
                    errors.append(f'{path.relative_to(ROOT)}:{line}: unmatched {c}')
                else:
                    stack.pop()
            i += 1; continue
        if state == 'line_comment':
            if c == '\n': state = 'code'
            i += 1; continue
        if state == 'block_comment':
            if c == '*' and n == '/': state = 'code'; i += 2
            else: i += 1
            continue
        if state == 'string':
            if c == '\\': i += 2
            elif c == '"': state = 'code'; i += 1
            else: i += 1
            continue
        if state == 'char':
            if c == '\\': i += 2
            elif c == "'": state = 'code'; i += 1
            else: i += 1
            continue
        if state == 'verbatim_string':
            if c == '"' and n == '"': i += 2
            elif c == '"': state = 'code'; i += 1
            else: i += 1
            continue
    if stack:
        for opening, opening_line in stack[-5:]:
            errors.append(f'{path.relative_to(ROOT)}:{opening_line}: unclosed {opening}')
    if state in {'block_comment', 'string', 'char', 'verbatim_string'}:
        errors.append(f'{path.relative_to(ROOT)}:{line}: unterminated lexical state {state}')


for cs in sorted(ROOT.rglob('*.cs')):
    if any(part in {'bin', 'obj'} for part in cs.parts):
        continue
    scan_csharp(cs)

projects = sorted(ROOT.rglob('*.csproj'))
for project in projects:
    try:
        tree = ET.parse(project)
    except ET.ParseError as exc:
        errors.append(f'{project.relative_to(ROOT)}: invalid XML: {exc}')
        continue
    for ref in tree.findall('.//ProjectReference'):
        include = ref.attrib.get('Include', '')
        target = (project.parent / include.replace('\\', '/')).resolve()
        if not target.exists():
            errors.append(f'{project.relative_to(ROOT)}: missing ProjectReference {include}')

sln = (ROOT / 'IVANCALC.Eaw.sln').read_text(encoding='utf-8')
for project in projects:
    rel = str(project.relative_to(ROOT)).replace('/', '\\')
    if rel not in sln:
        errors.append(f'{rel}: project is not listed in IVANCALC.Eaw.sln')

if errors:
    print('STATIC SOURCE COMPILE PREFLIGHT FAIL')
    for error in errors:
        print(error)
    sys.exit(1)

print('STATIC SOURCE COMPILE PREFLIGHT PASS')
print(f'C# files: {len(list(ROOT.rglob("*.cs")))}')
print(f'projects: {len(projects)}')
print('Note: lexical/project-reference preflight is not a substitute for dotnet build.')
