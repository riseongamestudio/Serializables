"""Exercise the default and capture-only caller with no inherited desktop marker."""
import importlib.util
import ast
import json
import os
from pathlib import Path
import sys
import tempfile
import types
import unittest
from unittest.mock import patch


class CaptureCallerTests(unittest.TestCase):
    def test_launchers_preserve_reviewed_test_sources_and_use_public_apis(self):
        tools = Path(__file__).parent
        for name in ('test_sertype.py', 'test_sernullable.py', 'test_reference_policy.py'):
            text = (tools / name).read_text(encoding='utf-8-sig')
            with self.subTest(launcher=name):
                self.assertNotIn('Get' + 'Field', text)
                self.assertNotIn('Non' + 'Public', text)
                self.assertNotIn('metadata_' + 'test', text)
                self.assertNotIn('original.replace', text)
                self.assertIn('from riseon.unity_process import run_unity', text)
                tree = ast.parse(text)
                for node in ast.walk(tree):
                    if isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute):
                        if node.func.attr in ('write_text', 'write_bytes', 'open'):
                            self.assertNotIn('Tests', ast.unparse(node.func.value), 'launcher writes tests')

    def test_default_and_capture_only_dispatch_to_the_shared_launcher(self):
        path = Path(__file__).with_name('test_sernullable.py')
        spec = importlib.util.spec_from_file_location('capture_caller', path)
        caller = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(caller)
        for capture_only in (False, True):
            with self.subTest(capture_only=capture_only), tempfile.TemporaryDirectory() as folder:
                root = Path(folder)
                output, sandbox = root / 'output', root / 'sandbox'
                version = sandbox / 'ProjectSettings/ProjectVersion.txt'
                version.parent.mkdir(parents=True)
                version.write_text('m_EditorVersion: 6000.3.19f1\n')
                if capture_only:
                    copy = output / 'SandboxCopy/ProjectSettings/ProjectVersion.txt'
                    copy.parent.mkdir(parents=True)
                    copy.write_bytes(version.read_bytes())
                    (output / 'checks-passed.json').write_text('{}')
                    (output / 'EditMode.xml').write_text('<test-run passed="1" failed="0"/>')
                calls = []

                def snapshot(original, destination, *args, **kwargs):
                    if Path(destination) == output / 'Serializables':
                        metadata = Path(destination) / 'Tests/Editor/SerTypeTests.cs'
                        metadata.parent.mkdir(parents=True, exist_ok=True)
                        metadata.write_bytes((path.parents[1] / 'Tests/Editor/SerTypeTests.cs').read_bytes())

                def launch(unity, flags, log, timeout, *, env, cwd):
                    copied = output / 'Serializables/Tests/Editor/SerTypeTests.cs'
                    if copied.exists():
                        self.assertEqual(copied.read_bytes(), (path.parents[1] / 'Tests/Editor/SerTypeTests.cs').read_bytes())
                    calls.append(list(flags))
                    self.assertEqual(env['SERNULLABLE_OUTPUT'], str(output))
                    self.assertEqual(env['SERNULLABLE_SHOTS'], str(output / 'shots'))
                    self.assertNotIn('SERNULLABLE_DESKTOP', env)
                    self.assertNotIn('RISEON_UNITY_DESKTOP', env)
                    self.assertEqual(timeout, 600)
                    if '-runTests' in flags:
                        (output / 'EditMode.xml').write_text('<test-run passed="1" failed="0"/>')
                    missing = Path(cwd).name == 'NoOdin'
                    Path(log).write_text("A.cs: error CS1029: needs Odin Inspector\nB.cs: error CS1029: needs Odin Inspector\n" if missing else '')
                    return 1 if missing else 0

                module = types.ModuleType('riseon.unity_process')
                module.run_unity = launch
                argv = [str(path), '--workdir', str(output), '--sandbox', str(sandbox),
                        '--utils', str(root / 'utils'), '--unity', str(root / 'Unity.exe'), '--tooling', str(root)]
                if capture_only:
                    argv += ['--capture-only', '--resume']
                environment = {key: value for key, value in os.environ.items()
                               if key.upper() not in ('SERNULLABLE_DESKTOP', 'RISEON_UNITY_DESKTOP')}
                with patch.dict(os.environ, environment, clear=True), patch.dict(sys.modules, {'riseon.unity_process': module}), \
                        patch.object(sys, 'argv', argv), patch.object(sys, 'path', list(sys.path)), \
                        patch.object(caller.shutil, 'copytree', side_effect=snapshot):
                    self.assertEqual(caller.main(), 0)
                captures = [flags for flags in calls if 'NullableCapture.All' in flags]
                self.assertEqual(len(captures), 1)
                self.assertNotIn('-nographics', captures[0])
                self.assertEqual(len(calls), 1 if capture_only else 4)
                self.assertEqual(json.loads((output / 'capture-runs.json').read_text()), 1)


if __name__ == '__main__':
    unittest.main(verbosity=2)
