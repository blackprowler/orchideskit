import importlib.util
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

CHECK_RESULTS = Path(__file__).resolve().parent.parent / '.github' / 'check_results.py'


def _write_reports(directory: Path, *, total: int, passed: int, not_executed: int = 0,
                   overall_rate: float = 0.93, orchid_rate: float = 1.0, store_rate: float = 0.99):
    trx = directory / 'results.trx'
    trx.write_text(
        f'<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
        f'<ResultSummary><Counters total="{total}" passed="{passed}" notExecuted="{not_executed}" /></ResultSummary>'
        f'</TestRun>',
        encoding='utf-8',
    )
    cobertura = directory / 'coverage.cobertura.xml'
    cobertura.write_text(
        f'<coverage line-rate="{overall_rate}" lines-valid="1000">'
        f'<packages><package name="Orchideskit" line-rate="{overall_rate}"><classes>'
        f'<class name="Orchideskit.Orchid" line-rate="{orchid_rate}" />'
        f'<class name="Orchideskit.OrchidStore" line-rate="{store_rate}" />'
        f'</classes></package></packages></coverage>',
        encoding='utf-8',
    )
    return trx, cobertura


def _run_check(trx: Path, cobertura: Path) -> subprocess.CompletedProcess:
    return subprocess.run(
        [sys.executable, str(CHECK_RESULTS), str(trx), str(cobertura)],
        capture_output=True,
        text=True,
        check=False,
    )


class CheckResultsTests(unittest.TestCase):
    def test_valid_suite_and_coverage_pass(self):
        with tempfile.TemporaryDirectory() as tmp:
            trx, cob = _write_reports(Path(tmp), total=584, passed=584)
            result = _run_check(trx, cob)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertIn('584 tests passed', result.stdout)

    def test_rejects_test_count_below_boundary_floor(self):
        with tempfile.TemporaryDirectory() as tmp:
            trx, cob = _write_reports(Path(tmp), total=100, passed=100)
            result = _run_check(trx, cob)
            self.assertNotEqual(result.returncode, 0)

    def test_rejects_skipped_tests(self):
        with tempfile.TemporaryDirectory() as tmp:
            trx, cob = _write_reports(Path(tmp), total=584, passed=583, not_executed=1)
            result = _run_check(trx, cob)
            self.assertNotEqual(result.returncode, 0)

    def test_rejects_overall_coverage_below_floor(self):
        with tempfile.TemporaryDirectory() as tmp:
            trx, cob = _write_reports(Path(tmp), total=584, passed=584, overall_rate=0.80)
            result = _run_check(trx, cob)
            self.assertNotEqual(result.returncode, 0)

    def test_rejects_core_domain_or_store_coverage_below_floor(self):
        for field in ('orchid_rate', 'store_rate'):
            with self.subTest(field=field), tempfile.TemporaryDirectory() as tmp:
                trx, cob = _write_reports(Path(tmp), total=584, passed=584, **{field: 0.85})
                result = _run_check(trx, cob)
                self.assertNotEqual(result.returncode, 0)

    def test_aggregates_partial_class_entries_across_files(self):
        with tempfile.TemporaryDirectory() as tmp:
            directory = Path(tmp)
            trx = directory / 'results.trx'
            trx.write_text(
                '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
                '<ResultSummary><Counters total="584" passed="584" notExecuted="0" /></ResultSummary>'
                '</TestRun>',
                encoding='utf-8',
            )
            cobertura = directory / 'coverage.cobertura.xml'
            cobertura.write_text(
                '<coverage line-rate="0.92" lines-valid="100">'
                '<packages><package name="Orchideskit" line-rate="0.92"><classes>'
                '<class name="Orchideskit.Orchid" line-rate="1.0">'
                '<lines><line number="1" hits="1" /></lines></class>'
                '<class name="Orchideskit.OrchidStore" filename="OrchidStore.cs" line-rate="1.0">'
                '<lines><line number="1" hits="1" /><line number="2" hits="1" /></lines></class>'
                '<class name="Orchideskit.OrchidStore" filename="OrchidStore.Backup.cs" line-rate="0.0">'
                '<lines><line number="1" hits="0" /><line number="2" hits="0" /></lines></class>'
                '</classes></package></packages></coverage>',
                encoding='utf-8',
            )
            result = _run_check(trx, cobertura)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn('50.0%', result.stderr)
