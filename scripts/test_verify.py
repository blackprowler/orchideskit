import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

from test_check_results import _write_reports
from test_scratch import BASH


ROOT = Path(__file__).resolve().parents[1]


class VerifyCheckout(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=os.environ.get('ArtifactsPath'))
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name) / 'checkout with spaces'
        for directory in ('scripts', '.github', 'tools', '.dotnet'):
            (self.root / directory).mkdir(parents=True)
        (self.root / 'Orchideskit.slnx').touch()
        for script in (ROOT / 'scripts').glob('*.sh'):
            shutil.copyfile(script, self.root / 'scripts' / script.name)
        shutil.copyfile(ROOT / '.github/check_results.py', self.root / '.github/check_results.py')

        # A plain argv passthrough succeeds but runs none of the required checks.
        self.tool('tools/verify', 'echo external verify >> calls')
        self.tool('tools/git', 'echo "git $*" >> calls')
        self.tool('tools/python3', '''
            case "$1" in
                -B) echo "python3 $*" >> calls; echo "Ran 24 tests in 0.30s" >&2 ;;
                scripts/*) echo "python3 $*" >> calls ;;
                *) exec "$REAL_PYTHON" "$@" ;;
            esac
        ''')
        self.tool('.dotnet/dotnet', '''
            echo "dotnet $*" >> calls
            echo "noisy SDK output"
            if [[ $1 == test ]]; then
                mkdir -p "$VSTestResultsDirectory/run"
                cp results.trx "$VSTestResultsDirectory/"
                cp coverage.cobertura.xml "$VSTestResultsDirectory/run/"
            fi
            if [[ $1 == "$FAIL_STEP" ]]; then
                printf '%20000s\\n' x
                echo "specific diagnostic" >&2
                exit 17
            fi
        ''')

    def tool(self, path, body):
        tool = self.root / path
        tool.write_text('#!/usr/bin/env bash\nset -eu\n' + body + '\n', newline='\n')
        tool.chmod(0o755)

    def verify(self, *args, fail='', passed=612, failed=0, skipped=0, coverage=0.93, malformed=False):
        trx, _ = _write_reports(self.root, total=passed + failed + skipped, passed=passed,
                                not_executed=skipped, overall_rate=coverage)
        trx.write_text('<TestRun>' if malformed else
                       trx.read_text().replace('<Counters ', f'<Counters failed="{failed}" '))
        return self.scratch('verify', *args, fail=fail)

    def scratch(self, *args, fail=''):
        (self.root / 'calls').write_text('')
        result = subprocess.run(
            [BASH, '-c', 'PATH="$PWD/tools:$PATH" bash scripts/scratch.sh "$@"', 'test', *args],
            cwd=self.root, text=True, stdin=subprocess.DEVNULL,
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
            env=dict(os.environ, REAL_PYTHON=Path(sys.executable).as_posix(), FAIL_STEP=fail))
        self.calls = (self.root / 'calls').read_text().splitlines()
        self.assertEqual(list((self.root / 'artifacts').iterdir()), [])
        return result


class VerifyTests(VerifyCheckout):
    def test_runs_complete_checks_once_and_reports_counts_and_coverage_concisely(self):
        result = self.verify()
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(self.calls, [
            'dotnet restore --locked-mode',
            'git diff --check',
            'python3 -B -m unittest discover -s scripts',
            'python3 scripts/code_health.py',
            'dotnet format --verify-no-changes --no-restore',
            'dotnet build -warnaserror --no-restore',
            'dotnet test --no-build --settings .github/ci.runsettings --logger trx',
            'python3 scripts/security.py',
        ])
        self.assertIn('24 Python tests', result.stdout)
        self.assertIn('612 passed, 0 failed, 0 skipped', result.stdout)
        self.assertIn('Line coverage: 93.0%', result.stdout)
        self.assertNotIn('noisy SDK output', result.stdout)
        self.assertLess(len(result.stdout), 600)

    def test_failed_suite_reports_counts_and_stops_before_security(self):
        result = self.verify(fail='test', failed=3, skipped=1)
        self.assertEqual(result.returncode, 17)
        self.assertIn('612 passed, 3 failed, 1 skipped', result.stdout)
        self.assertNotIn('python3 scripts/security.py', self.calls)

    def test_malformed_trx_fails_without_masking_a_suite_failure(self):
        for fail, status in (('', 1), ('test', 17)):
            with self.subTest(fail=fail):
                result = self.verify(fail=fail, malformed=True)
                self.assertEqual(result.returncode, status)
                self.assertIn('ParseError', result.stdout)
                self.assertNotIn('python3 scripts/security.py', self.calls)

    def test_ci_rejects_skips_low_discovery_and_low_coverage_even_after_test_success(self):
        for case in ({'skipped': 1}, {'passed': 12}, {'coverage': 0.3}):
            with self.subTest(case=case):
                result = self.verify(**case)
                self.assertNotEqual(result.returncode, 0)
                self.assertNotIn('python3 scripts/security.py', self.calls)

    def test_stops_on_first_failure_and_offers_full_replay(self):
        result = self.verify(fail='restore')
        self.assertEqual(result.returncode, 17)
        self.assertEqual(self.calls, ['dotnet restore --locked-mode'])
        self.assertIn('restore', result.stdout)
        self.assertIn('specific diagnostic', result.stdout)
        self.assertIn('bash scripts/scratch.sh verify --verbose', result.stdout)
        self.assertLess(len(result.stdout), 6000)
        verbose = self.verify('--verbose', fail='restore')
        self.assertEqual(verbose.returncode, 17)
        self.assertIn('noisy SDK output', verbose.stdout)
        self.assertGreater(len(verbose.stdout), 20000)
