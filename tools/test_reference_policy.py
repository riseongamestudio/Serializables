"""Run the Odin reference-policy integration fixture in a temporary Unity project."""
from pathlib import Path
import sys
import argparse
import json
import shutil
import subprocess
import time


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--workdir', required=True, type=Path)
    parser.add_argument('--odin', required=True, type=Path, help='Existing Sirenix folder to copy')
    parser.add_argument('--unity', required=True, type=Path, help='Unity Editor executable')
    parser.add_argument('--utils', required=True, type=Path, help='Local Utils/Core package')
    parser.add_argument('--player', action='store_true', help='Also compile Android and iOS scripts')
    parser.add_argument('--tooling', type=Path, required=True, help='Verified pinned UPM checkout or bundle')
    args = parser.parse_args()
    sys.path.insert(0, str(args.tooling.resolve() / 'tools'))
    from riseon.unity_process import run_unity
    repo = Path(__file__).resolve().parents[1]
    output = args.workdir.resolve()
    if not output.is_relative_to(Path('D:/Temp').resolve()):
        parser.error('--workdir must be under D:/Temp')
    project = output / 'UnityTest'
    assets = project / 'Assets'
    settings = project / 'ProjectSettings'
    packages = project / 'Packages'
    for folder in (assets / 'Editor', settings, packages):
        folder.mkdir(parents=True, exist_ok=True)
    shutil.copytree(args.odin, assets / 'Plugins/Sirenix', dirs_exist_ok=True)
    fixtures = repo / 'tools/fixtures~'
    shutil.copy2(fixtures / 'TransientPickerFixture.cs', assets / 'Editor/TransientPickerFixture.cs')
    shutil.copy2(fixtures / 'PolicyTarget.cs', assets / 'PolicyTarget.cs')
    shutil.copy2(fixtures / 'ReferencePolicyProbe.cs', assets / 'Editor/ReferencePolicyProbe.cs')
    if not (settings / 'ProjectSettings.asset').exists():
        (settings / 'ProjectSettings.asset').write_text('''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!129 &1
PlayerSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 28
  companyName: RiseOn
  productName: Reference Policy Probe
  scriptingDefineSymbols:
    Android: ODIN_INSPECTOR
    Standalone: ODIN_INSPECTOR
    iPhone: ODIN_INSPECTOR
''', encoding='utf-8')
    (settings / 'ProjectVersion.txt').write_text('m_EditorVersion: 6000.3.19f1\n', encoding='utf-8')
    manifest = {'dependencies': {
        'com.riseon.serializables': 'file:' + repo.as_posix(),
        'com.riseon.utils': 'file:' + args.utils.resolve().as_posix(),
        'com.unity.modules.imgui': '1.0.0',
        'com.unity.modules.uielements': '1.0.0',
        'com.unity.nuget.newtonsoft-json': '3.2.1',
        'com.unity.mathematics': '1.3.2',
    }}
    (packages / 'manifest.json').write_text(json.dumps(manifest, indent=2), encoding='utf-8')
    methods = ['Run', 'RunPicker', 'CompilePlayers'] if args.player else ['Run', 'RunPicker']
    for method in methods:
        command = [str(args.unity), '-batchmode', '-nographics', '-quit', '-projectPath', str(project),
                   '-logFile', str(output / (method + '.log')), '-executeMethod', 'ReferencePolicyProbe.' + method]
        started = time.monotonic()
        try:
            flags = command[1:]
            index = flags.index('-logFile'); log = Path(flags[index + 1]); del flags[index:index + 2]
            code = run_unity(args.unity, flags, log, 300, cwd=project)
            receipt = {'command': command, 'exit': code, 'seconds': round(time.monotonic() - started, 2)}
        except subprocess.TimeoutExpired:
            receipt = {'command': command, 'timeout': 300}
        (output / (method + '-command.json')).write_text(json.dumps(receipt, indent=2), encoding='utf-8')
        print(json.dumps(receipt))
        if receipt.get('exit', 1) != 0:
            return receipt.get('exit', 1)
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
