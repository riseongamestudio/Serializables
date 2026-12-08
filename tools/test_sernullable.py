"""Verify SerNullable in an isolated copy of licensed PackageSandbox inputs."""
from pathlib import Path
import sys
import argparse
import json
import os
import re
import shutil
import subprocess
import time
import xml.etree.ElementTree as ET


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--workdir', type=Path, required=True)
    parser.add_argument('--sandbox', type=Path, required=True)
    parser.add_argument('--utils', type=Path, required=True)
    parser.add_argument('--unity', type=Path, required=True)
    parser.add_argument('--resume', action='store_true', help='Reuse this isolated output and its imported Library')
    phase = parser.add_mutually_exclusive_group()
    phase.add_argument('--checks-only', action='store_true', help='Run EditMode, player compile and missing-Odin checks without Inspector captures')
    phase.add_argument('--capture-only', action='store_true', help='Capture all cases together after successful checks in this output')
    parser.add_argument('--tooling', type=Path, required=True, help='Verified pinned UPM checkout or bundle')
    args = parser.parse_args()
    sys.path.insert(0, str(args.tooling.resolve() / 'tools'))
    from riseon.unity_process import run_unity
    output = args.workdir.resolve()
    if output.exists() and not args.resume:
        parser.error('--workdir must be new; existing evidence is preserved')
    if args.capture_only and not args.resume:
        parser.error('--capture-only requires --resume after --checks-only')
    if args.resume and not (output / 'SandboxCopy/ProjectSettings/ProjectVersion.txt').is_file():
        parser.error('--resume requires an existing isolated SandboxCopy')
    if args.utils.resolve() == (output / 'Utils').resolve():
        parser.error('--utils must be an input outside this output snapshot')
    output.mkdir(parents=True, exist_ok=True)
    source = Path(__file__).resolve().parents[1]
    project = output / 'SandboxCopy'
    for name in ('Assets/Plugins', 'Packages', 'ProjectSettings'):
        (project / name).mkdir(parents=True, exist_ok=True)
    excludes = shutil.ignore_patterns('.git', '.riseon-cache', '*.pass', '*.p8', '*.keystore', '*.jks', 'riseon-play-api.json', 'google-services.json', 'GoogleService-Info.plist')
    for original, destination in ((source, output / 'Serializables'), (args.utils, output / 'Utils')):
        shutil.copytree(original, destination, ignore=excludes, dirs_exist_ok=args.resume)
    if not args.resume:
        shutil.copytree(args.sandbox / 'Assets/Plugins/Sirenix', project / 'Assets/Plugins/Sirenix', ignore=excludes)
    shutil.copy2(args.sandbox / 'ProjectSettings/ProjectVersion.txt', project / 'ProjectSettings/ProjectVersion.txt')
    shutil.copytree(source / 'tools/sernullable-fixtures~', project / 'Assets', dirs_exist_ok=True)
    (project / 'Assets/Editor').mkdir(parents=True, exist_ok=True)
    shutil.copy2(source / 'tools/fixtures~/TransientPickerFixture.cs', project / 'Assets/Editor/TransientPickerFixture.cs')
    # This metadata-only test never shows its window. Select transient mode so its
    # OnDestroy cannot persist a default window size. Keep every test assertion.
    metadata_test = output / 'Serializables/Tests/Editor/SerTypeTests.cs'
    original = metadata_test.read_bytes()
    constructor = b'var window = ScriptableObject.CreateInstance<ChoiceSearchWindow>();'
    replacement = constructor + b' typeof(SearchWindow).GetField("mode", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, SearchWindowMode.DropDown);'
    if original.count(constructor) != 1:
        raise RuntimeError('Expected exactly one unshown metadata window fixture')
    metadata_test.write_bytes(original.replace(constructor, replacement))
    settings = '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!129 &1\nPlayerSettings:\n  serializedVersion: 28\n  companyName: RiseOn\n  productName: SerNullable Probe\n  scriptingDefineSymbols:\n    Standalone: ODIN_INSPECTOR\n    Android: ODIN_INSPECTOR\n    iPhone: ODIN_INSPECTOR\n'
    (project / 'ProjectSettings/ProjectSettings.asset').write_text(settings)
    dependencies = {'com.riseon.serializables': 'file:' + (output / 'Serializables').as_posix(), 'com.riseon.utils': 'file:' + (output / 'Utils').as_posix(), 'com.unity.test-framework': '1.6.0', 'com.unity.nuget.newtonsoft-json': '3.2.1', 'com.unity.mathematics': '1.3.2'}
    for module in ('imgui', 'uielements', 'jsonserialize', 'physics2d', 'physics', 'animation', 'audio', 'imageconversion', 'androidjni'):
        dependencies['com.unity.modules.' + module] = '1.0.0'
    (project / 'Packages/manifest.json').write_text(json.dumps({'dependencies': dependencies, 'testables': ['com.riseon.serializables']}, indent=2))
    env = dict(os.environ, SERNULLABLE_OUTPUT=str(output), SERNULLABLE_SHOTS=str(output / 'shots'))
    receipts_path = output / 'receipts.json'
    receipts = json.loads(receipts_path.read_text()) if args.resume and receipts_path.exists() else []

    def run(name, flags, graphics=False, project_path=project, expect_missing_odin=False):
        command = [str(args.unity), '-batchmode', '-job-worker-count', '2'] + ([] if graphics else ['-nographics']) + ['-projectPath', str(project_path), '-logFile', str(output / (name + '.log'))] + flags
        receipt = {'name': name, 'command': command}
        started = time.monotonic()
        try:
            flags = command[1:]
            index = flags.index('-logFile'); del flags[index:index + 2]
            receipt['exit'] = run_unity(args.unity, flags, output / (name + '.log'), 600, env=env, cwd=project_path)
        except subprocess.TimeoutExpired:
            receipt['timeout'] = 600
        receipt['seconds'] = round(time.monotonic() - started, 2)
        log = (output / (name + '.log')).read_text(encoding='utf-8-sig', errors='replace')
        errors = sorted(set(re.findall(r'^.*error CS\d+.*$|^\w*Exception:.*$|^Crash!!!.*$', log, re.MULTILINE)))
        receipt['errors'] = errors
        receipts.append(receipt)
        (output / 'receipts.json').write_text(json.dumps(receipts, indent=2))
        print(name, receipt.get('exit'), receipt['seconds'], 'seconds', flush=True)
        if expect_missing_odin:
            return receipt.get('exit') != 0 and len(errors) == 2 and all("error CS1029" in item and 'needs Odin Inspector' in item for item in errors)
        return receipt.get('exit') == 0 and not errors

    result = output / 'EditMode.xml'
    if not args.capture_only:
        if not run('EditMode', ['-runTests', '-testPlatform', 'EditMode', '-testResults', str(result)], graphics=True):
            return 1
    elif not (output / 'checks-passed.json').exists():
        parser.error('Run --checks-only successfully before --capture-only')
    tests = ET.parse(result).getroot().attrib
    if int(tests.get('failed', 0)) or int(tests.get('passed', 0)) == 0:
        return 1
    if not args.capture_only:
        if not run('players', ['-quit', '-executeMethod', 'NullableCompile.Run']):
            return 1
    no_odin = output / 'NoOdin'
    for folder in ('Assets', 'ProjectSettings', 'Packages'):
        (no_odin / folder).mkdir(parents=True, exist_ok=True)
    shutil.copy2(project / 'ProjectSettings/ProjectVersion.txt', no_odin / 'ProjectSettings/ProjectVersion.txt')
    minimal = {name: value for name, value in dependencies.items() if name.startswith('com.riseon.') or name.startswith('com.unity.modules.')}
    (no_odin / 'Packages/manifest.json').write_text(json.dumps({'dependencies': minimal}, indent=2))
    if not args.capture_only:
        if not run('no-odin', ['-quit'], project_path=no_odin, expect_missing_odin=True):
            return 1
        (output / 'checks-passed.json').write_text(json.dumps({'editMode': tests, 'players': ['Android', 'iOS'], 'missingOdin': 'Only the two expected Requirements diagnostics'}, indent=2))
    if not args.checks_only:
        counter = output / 'capture-runs.json'
        attempts = json.loads(counter.read_text()) if counter.exists() else 0
        if attempts >= 3:
            parser.error('The three-run capture budget for this output is exhausted')
        counter.write_text(json.dumps(attempts + 1))
        if not run('all-inspectors', ['-executeMethod', 'NullableCapture.All'], graphics=True):
            return 1
    summary = {'editMode': tests, 'screenshots': len(list((output / 'shots').glob('*.png'))), 'gestures': sum(len(path.read_text().splitlines()) for path in (output / name for name in ('gestures-scalars.txt', 'gestures-structure.txt', 'gestures-mixed.txt', 'gestures-nulls.txt', 'gestures-nulls-mixed.txt')) if path.exists()), 'missingOdin': 'Only the two expected Requirements diagnostics'}
    (output / 'summary.json').write_text(json.dumps(summary, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
