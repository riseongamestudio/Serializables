"""Run SerType tests and optional IL2CPP build in an isolated copy of licensed sandbox inputs."""
from pathlib import Path
import sys
import argparse
import json
import os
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
    parser.add_argument('--build', action='store_true')
    parser.add_argument('--tooling', type=Path, required=True, help='Verified pinned UPM checkout or bundle')
    args = parser.parse_args()
    sys.path.insert(0, str(args.tooling.resolve() / 'tools'))
    from riseon.unity_process import run_unity
    output = args.workdir.resolve()
    if output.exists():
        parser.error('--workdir must be new; existing evidence is never overwritten')
    output.mkdir(parents=True)
    source = Path(__file__).resolve().parents[1]
    project = output / 'SandboxCopy'
    for folder in ('Assets/Plugins', 'Assets/Editor', 'Packages', 'ProjectSettings'):
        (project / folder).mkdir(parents=True, exist_ok=True)
    for original, destination in ((source, output / 'Serializables'), (args.utils, output / 'Utils')):
        shutil.copytree(original, destination, ignore=shutil.ignore_patterns('.git', '.riseon-cache', '*.pass', '*.p8', '*.keystore', '*.jks', 'riseon-play-api.json', 'google-services.json', 'GoogleService-Info.plist'))
    shutil.copytree(args.sandbox / 'Assets/Plugins/Sirenix', project / 'Assets/Plugins/Sirenix')
    shutil.copy2(args.sandbox / 'ProjectSettings/ProjectVersion.txt', project / 'ProjectSettings/ProjectVersion.txt')
    shutil.copytree(source / 'tools/sertype-fixtures~', project / 'Assets', dirs_exist_ok=True)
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
    settings = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!129 &1\nPlayerSettings:\n  serializedVersion: 28\n  companyName: RiseOn\n  productName: SerType Probe\n  scriptingDefineSymbols:\n    Standalone: ODIN_INSPECTOR\n    Android: ODIN_INSPECTOR\n    iPhone: ODIN_INSPECTOR\n"
    (project / 'ProjectSettings/ProjectSettings.asset').write_text(settings, encoding='utf-8')
    deps = {'com.riseon.serializables': 'file:' + (output / 'Serializables').as_posix(), 'com.riseon.utils': 'file:' + (output / 'Utils').as_posix(), 'com.unity.test-framework': '1.6.0', 'com.unity.nuget.newtonsoft-json': '3.2.1', 'com.unity.mathematics': '1.3.2'}
    for module in ('imgui', 'uielements', 'jsonserialize', 'physics2d', 'physics', 'animation', 'audio', 'imageconversion', 'androidjni'):
        deps['com.unity.modules.' + module] = '1.0.0'
    (project / 'Packages/manifest.json').write_text(json.dumps({'dependencies': deps, 'testables': ['com.riseon.serializables']}, indent=2), encoding='utf-8')
    env = dict(os.environ, SERTYPE_PROBE_OUTPUT=str(output), GRADLE_USER_HOME=str(output / 'GradleHome'))

    def run(name, flags, timeout=600):
        graphics = name == 'EditMode'
        command = [str(args.unity), '-batchmode'] + ([] if graphics else ['-nographics']) + ['-projectPath', str(project), '-logFile', str(output / (name + '.log'))] + flags
        started = time.monotonic()
        receipt = {'command': command}
        try:
            flags = command[1:]
            index = flags.index('-logFile'); del flags[index:index + 2]
            code = run_unity(args.unity, flags, output / (name + '.log'), timeout, env=env, cwd=project)
            receipt.update(exit=code, seconds=round(time.monotonic() - started, 2))
        except subprocess.TimeoutExpired:
            receipt.update(timeout=timeout)
        (output / (name + '-receipt.json')).write_text(json.dumps(receipt, indent=2), encoding='utf-8')
        print(name, receipt)
        return receipt.get('exit') == 0

    for mode in ('EditMode', 'PlayMode'):
        result = output / (mode + '.xml')
        if not run(mode, ['-runTests', '-testPlatform', mode, '-testResults', str(result)]):
            return 1
        root = ET.parse(result).getroot()
        if int(root.attrib.get('failed', 0)) or int(root.attrib.get('passed', 0)) == 0:
            return 1
    if not run('compile-players', ['-quit', '-executeMethod', 'SerTypeBuildProbe.CompilePlayers']):
        return 1
    if args.build:
        if not run('setup', ['-quit', '-executeMethod', 'SerTypeBuildProbe.Setup']):
            return 1
        if not run('android-build', ['-quit', '-buildTarget', 'Android', '-executeMethod', 'SerTypeBuildProbe.Build'], 1800):
            return 1
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
