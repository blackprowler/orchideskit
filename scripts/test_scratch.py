from pathlib import Path
import os
import subprocess
import tempfile
import unittest


SCRIPT = Path(__file__).with_name('scratch.sh').resolve()
BASH = 'bash'
if os.name == 'nt':
    # Windows can find WSL's bash.exe in System32 before Git Bash on PATH.
    git_shell = subprocess.check_output(['git', 'var', 'GIT_SHELL_PATH'], text=True).strip()
    BASH = Path(git_shell).with_name('bash.exe').as_posix()


class ScratchTests(unittest.TestCase):
    def test_default_runs_the_unfiltered_local_suite_in_a_fresh_directory(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / 'Orchideskit.slnx').touch()
            executable = root / '.dotnet' / 'dotnet'
            executable.parent.mkdir()
            executable.write_text(
                '#!/usr/bin/env bash\nset -eu\n'
                'touch "$ArtifactsPath/build"\n'
                'printf "%s\\n" "$ArtifactsPath" "$@"\n', newline='\n')
            executable.chmod(0o755)
            runs = set()
            for _ in range(2):
                output = subprocess.check_output([BASH, SCRIPT.as_posix()], cwd=root, text=True)
                path, *args = output.splitlines()
                self.assertEqual(args, ['test'])
                self.assertEqual(Path(path).parent, root / 'artifacts')
                self.assertFalse(Path(path).exists())
                runs.add(path)
            self.assertEqual(len(runs), 2)

    def test_only_this_runs_outputs_disappear_even_on_failure(self):
        for status in (0, 7):
            with self.subTest(status=status), tempfile.TemporaryDirectory() as tmp:
                root = Path(tmp) / 'checkout with spaces'
                other = root / 'artifacts' / 'run.other'
                other.mkdir(parents=True)
                (root / 'Orchideskit.slnx').touch()
                (other / 'keep').write_text('in use')
                env = dict(os.environ, ArtifactsPath='bin', VSTestResultsDirectory='TestResults',
                           ORCHIDESKIT_DATA_DIR='collection')
                command = """
                    set -eu
                    mkdir -p "$ArtifactsPath/obj" "$VSTestResultsDirectory" "$ORCHIDESKIT_DATA_DIR"
                    touch "$ArtifactsPath/obj/generated" "$VSTestResultsDirectory/result.trx"
                    touch "$ORCHIDESKIT_DATA_DIR/collection.db"
                    printf '%s\\n' "$ArtifactsPath" "$VSTestResultsDirectory" "$ORCHIDESKIT_DATA_DIR"
                    exit "$1"
                """
                result = subprocess.run(
                    [BASH, SCRIPT.as_posix(), BASH, '-c', command, 'test', str(status)],
                    cwd=root, env=env, text=True, stdout=subprocess.PIPE)
                self.assertEqual(result.returncode, status)
                paths = [Path(p) for p in result.stdout.splitlines()]
                self.assertEqual(len(paths), 3)
                for path in paths:
                    self.assertFalse((root / path).exists(), f'Leaked output at {path}')
                run, results, collection = paths
                self.assertEqual(run.parent, root / 'artifacts')
                self.assertEqual(results.parent, run)
                self.assertEqual(collection.parent, run)
                self.assertNotEqual(run, other)
                self.assertEqual((other / 'keep').read_text(), 'in use')
                self.assertEqual(list((root / 'artifacts').iterdir()), [other])
