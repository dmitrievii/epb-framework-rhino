#!/usr/bin/env python3
"""Run dotnet with the explicitly selected local SDK, outside repository authority."""
import json, os, pathlib, shutil, subprocess, sys, tempfile

ROOT = pathlib.Path(__file__).resolve().parents[1]
POLICY = ROOT / 'build' / 'local-sdk.json'

def main():
    policy = json.loads(POLICY.read_text(encoding='utf-8'))
    sdk = policy['sdk']['version']
    dotnet = os.environ.get('EPB_DOTNET', 'dotnet')
    if not shutil.which(dotnet) and not pathlib.Path(dotnet).is_file():
        raise SystemExit(f'Local dotnet executable not found: {dotnet}')
    args = []
    for arg in sys.argv[1:]:
        candidate = ROOT / arg
        args.append(str(candidate) if not arg.startswith('-') and candidate.is_file() else arg)
    if not args:
        raise SystemExit('usage: local_dotnet.py <dotnet arguments>')
    with tempfile.TemporaryDirectory(prefix='epb-local-sdk-') as td:
        staging = pathlib.Path(td)
        (staging / 'global.json').write_text(json.dumps({'sdk': {'version': sdk, 'allowPrerelease': policy['sdk']['allowPrerelease']}}, indent=2) + '\n', encoding='utf-8')
        env = os.environ.copy()
        env['DOTNET_CLI_TELEMETRY_OPTOUT'] = '1'
        env['DOTNET_NOLOGO'] = '1'
        env['EPB_LOCAL_SDK_ACTIVE'] = '1'
        return subprocess.run([dotnet, *args], cwd=staging, env=env).returncode

if __name__ == '__main__':
    raise SystemExit(main())
