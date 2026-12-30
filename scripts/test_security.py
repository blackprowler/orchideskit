import shutil
import unittest

from security import checks_for
from test_verify import ROOT, VerifyCheckout


class SecuritySelection(unittest.TestCase):
    def test_docs_only_need_secrets(self):
        self.assertEqual(checks_for(['README.md']), {'secrets'})

    def test_code_and_workflows_combine_without_network_audit(self):
        paths = ['tests/Example.cs', '.github/workflows/ci.yml']
        self.assertEqual(checks_for(paths), {'secrets', 'code', 'workflow'})

    def test_sonarlint_config_triggers_code_checks(self):
        self.assertEqual(checks_for(['SonarLint.xml']), {'secrets', 'code'})

    def test_dependency_changes_include_build(self):
        for path in ['NuGet.Config', 'Directory.Build.props', 'global.json',
                     'src/App.csproj', 'tests/packages.lock.json']:
            with self.subTest(path=path):
                self.assertEqual(checks_for([path]), {'secrets', 'dependencies', 'code'})

    def test_scanner_changes_require_full_run(self):
        for path in ['scripts/security.py', '.semgrep/csharp.yml', '.githooks/pre-commit']:
            self.assertIn('history', checks_for([path]))

    def test_full_scan_even_without_edits(self):
        self.assertEqual(checks_for([]), set())
        self.assertEqual(checks_for([], full=True),
                         {'secrets', 'history', 'dependencies', 'workflow', 'code'})


# Native Python on Windows cannot spawn the Bash stubs used by verify.sh.
# Run the real CLI and intercept only its external processes on both platforms.
SECURITY_RUNNER = r'''
import os
from pathlib import Path
import runpy
import subprocess
import sys

def record(args):
    with Path('calls').open('a') as log:
        print(*args, file=log)

def git(args):
    if args[:2] == ['git', 'diff']:
        record(['diff', args[args.index('--end-of-options') + 1]])
        return Path('tracked').read_bytes()
    if args[:2] == ['git', 'ls-files']:
        return Path('locks' if '--cached' in args else 'untracked').read_bytes()
    raise AssertionError(args)

def run(args, *, check):
    record(args)
    if not check:
        raise AssertionError(args)
    if os.environ['FAIL_STEP'] == ' '.join(args):
        raise subprocess.CalledProcessError(19, args)
    return subprocess.CompletedProcess(args, 0)

subprocess.check_output = git
subprocess.run = run
sys.argv.pop(0)
runpy.run_path(sys.argv[0], run_name='__main__')
'''

BUILD = 'dotnet build -warnaserror --no-restore'
SUITE = 'dotnet test --no-build --settings .github/ci.runsettings --logger trx'
STAGED = 'gitleaks git --pre-commit --staged --redact'
FILE = 'gitleaks dir --no-banner --log-level warn --redact -- '
HISTORY = 'gitleaks git --redact --log-opts=--all'
WORKFLOW = 'zizmor --offline .github'
AUDIT = './.dotnet/dotnet restore --locked-mode --force -warnaserror:NU1900,NU1905'
OSV = 'osv-scanner scan source --lockfile=src/packages.lock.json --lockfile=tests/packages.lock.json'
SECURITY_BUILD = './.dotnet/dotnet build --no-restore -warnaserror'
SEMGREP = ('semgrep scan --config .semgrep --no-git-ignore --metrics=off --disable-version-check '
           '--error --strict --disable-nosem src tests')


class SecurityBuilds(VerifyCheckout):
    def setUp(self):
        super().setUp()
        shutil.copyfile(ROOT / 'scripts/security.py', self.root / 'scripts/security.py')
        (self.root / 'tools/security_runner.py').write_text(SECURITY_RUNNER)
        (self.root / 'tools/python3').rename(self.root / 'tools/python-stub')
        self.security_command()
        (self.root / 'locks').write_bytes(b'src/packages.lock.json\0tests/packages.lock.json\0')
        self.changes('Plant.cs')

    def security_command(self, command='exec "$REAL_PYTHON" -B tools/security_runner.py "$@"'):
        self.tool('tools/python3', '''
            if [[ $1 != scripts/security.py ]]; then
                exec tools/python-stub "$@"
            fi
        ''' + command)

    def changes(self, tracked='', untracked=''):
        for name, path in (('tracked', tracked), ('untracked', untracked)):
            (self.root / name).write_bytes(path.encode() + b'\0' if path else b'')
            if path:
                (self.root / path).parent.mkdir(parents=True, exist_ok=True)
                (self.root / path).touch()

    def test_verify_builds_once_and_scans_tracked_and_untracked_changes(self):
        self.changes('.github/workflows/check.yml', 'New plant.cs')
        result = self.verify()
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls[self.calls.index(BUILD):], [
            BUILD, SUITE, 'diff HEAD', STAGED, FILE + '.github/workflows/check.yml',
            FILE + 'New plant.cs', WORKFLOW, SEMGREP,
        ])

    def test_verify_cannot_cover_a_second_security_call_in_the_same_scratch_run(self):
        self.security_command('''
            "$REAL_PYTHON" -B tools/security_runner.py "$@"
            exec "$REAL_PYTHON" -B tools/security_runner.py "$@"
        ''')
        result = self.verify('--verbose')
        self.assertEqual(result.returncode, 0, result.stdout)
        scans = ['diff HEAD', STAGED, FILE + 'Plant.cs']
        self.assertEqual(self.calls[self.calls.index(BUILD):],
                         [BUILD, SUITE, *scans, SEMGREP, *scans, SECURITY_BUILD, SEMGREP])

    def test_forced_scan_consumes_the_build_even_if_the_wrapper_replays_its_input(self):
        self.security_command('''
            cat > "$ArtifactsPath/wrapper-input"
            "$REAL_PYTHON" -B tools/security_runner.py "$@" --full < "$ArtifactsPath/wrapper-input"
            exec "$REAL_PYTHON" -B tools/security_runner.py "$@" < "$ArtifactsPath/wrapper-input"
        ''')
        result = self.verify()
        self.assertEqual(result.returncode, 0, result.stdout)
        scans = ['diff HEAD', STAGED, FILE + 'Plant.cs']
        self.assertEqual(self.calls[self.calls.index(BUILD):], [
            BUILD, SUITE, *scans, HISTORY, WORKFLOW, AUDIT, OSV, SECURITY_BUILD, SEMGREP,
            *scans, SECURITY_BUILD, SEMGREP,
        ])

    def test_explicit_base_or_another_scratch_run_cannot_claim_the_build(self):
        for command in ('exec "$REAL_PYTHON" -B tools/security_runner.py "$@" --base HEAD',
                        'exec bash scripts/scratch.sh "$REAL_PYTHON" -B tools/security_runner.py "$@"'):
            with self.subTest(command=command):
                self.security_command(command)
                result = self.verify()
                self.assertEqual(result.returncode, 0, result.stdout)
                self.assertEqual(self.calls[self.calls.index(BUILD):], [
                    BUILD, SUITE, 'diff HEAD', STAGED, FILE + 'Plant.cs', SECURITY_BUILD, SEMGREP,
                ])

    def test_standalone_and_pre_push_code_checks_still_build(self):
        for args in ((), ('--base', 'HEAD'), ('--base', 'origin/main')):
            with self.subTest(args=args):
                result = self.scratch('python3', 'scripts/security.py', *args)
                self.assertEqual(result.returncode, 0, result.stdout)
                self.assertEqual(self.calls, [
                    'diff ' + (args[-1] if args else 'HEAD'), STAGED, FILE + 'Plant.cs',
                    SECURITY_BUILD, SEMGREP,
                ])

    def test_forced_restore_requires_a_new_build_before_semgrep(self):
        for path, extra in (('src/App.csproj', []), ('scripts/security.py', [HISTORY, WORKFLOW])):
            with self.subTest(path=path):
                self.changes(path)
                result = self.verify()
                self.assertEqual(result.returncode, 0, result.stdout)
                self.assertEqual(self.calls[self.calls.index(BUILD):], [
                    BUILD, SUITE, 'diff HEAD', STAGED, FILE + path, *extra,
                    AUDIT, OSV, SECURITY_BUILD, SEMGREP,
                ])

    def test_explicit_full_scan_on_a_clean_checkout_audits_and_builds(self):
        self.changes()
        result = self.scratch('python3', 'scripts/security.py', '--full')
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls, ['diff HEAD', STAGED, HISTORY, WORKFLOW, AUDIT, OSV,
                                      SECURITY_BUILD, SEMGREP])

    def test_failed_build_prevents_tests_and_security(self):
        result = self.verify(fail='build')
        self.assertEqual(result.returncode, 17, result.stdout)
        self.assertEqual(self.calls[-1], BUILD)

    def test_verify_preserves_security_failures_and_stops_immediately(self):
        for last in (STAGED, SEMGREP, HISTORY, WORKFLOW, AUDIT, OSV, SECURITY_BUILD):
            with self.subTest(last=last):
                self.changes('Plant.cs' if last in (STAGED, SEMGREP) else 'scripts/security.py')
                result = self.verify(fail=last)
                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertIn('exit status 19', result.stdout)
                self.assertEqual(self.calls[-1], last)

    def test_missing_locks_stop_verification_after_forced_restore(self):
        self.changes('global.json')
        (self.root / 'locks').write_bytes(b'')
        result = self.verify()
        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn('No NuGet lock files found.', result.stdout)
        self.assertEqual(self.calls[-1], AUDIT)
