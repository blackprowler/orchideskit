from pathlib import Path
import tempfile
import unittest

from code_health import PROD_AXAML_LIMIT, PROD_CS_LIMIT, TEST_CS_LIMIT, check_repository


class CodeHealthTests(unittest.TestCase):
    def _write(self, root: Path, rel: str, content: str) -> None:
        target = root / rel
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(content, encoding='utf-8')

    def test_clean_files_within_caps_pass(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._write(root, 'src/Orchideskit/Sample.cs', 'namespace Orchideskit;\n' * 10)
            self._write(root, 'src/Orchideskit/Sample.axaml', '<UserControl />\n' * 10)
            self._write(root, 'tests/Orchideskit.Tests/SampleTests.cs', 'namespace Orchideskit.Tests;\n' * 10)
            self.assertEqual(check_repository(root, ceilings={}, allowlist=set()), [])

    def test_new_files_exceeding_default_caps_fail(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._write(root, 'src/Orchideskit/Big.cs', '// line\n' * (PROD_CS_LIMIT + 1))
            self._write(root, 'src/Orchideskit/Big.axaml', '<!-- line -->\n' * (PROD_AXAML_LIMIT + 1))
            self._write(root, 'tests/Orchideskit.Tests/BigTests.cs', '// line\n' * (TEST_CS_LIMIT + 1))
            violations = check_repository(root, ceilings={}, allowlist=set())
            self.assertEqual(len(violations), 3)

    def test_ratcheted_file_may_shrink_but_not_grow(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            ceilings = {'src/Orchideskit/Legacy.axaml': 500}
            self._write(root, 'src/Orchideskit/Legacy.axaml', '<!-- line -->\n' * 500)
            self.assertEqual(check_repository(root, ceilings=ceilings, allowlist=set()), [])
            self._write(root, 'src/Orchideskit/Legacy.axaml', '<!-- line -->\n' * 501)
            violations = check_repository(root, ceilings=ceilings, allowlist=set())
            self.assertEqual(len(violations), 1)
            self.assertIn('exceeds limit of 500', violations[0])

    def test_suppressions_and_skipped_tests_fail(self):
        cases = [
            ('pragma-disable', '#pragma warning disable CS0168\n'),
            ('suppress-message', '[SuppressMessage("Design", "CA1031")]\n'),
            ('nosem-comment', 'var x = 1; // nosemgrep: parameterize-command-text\n'),
            ('skipped-test', '[Fact(Skip = "flaky")]\npublic void Bad() { }\n'),
        ]
        for rule_name, snippet in cases:
            with self.subTest(rule=rule_name), tempfile.TemporaryDirectory() as tmp:
                root = Path(tmp)
                self._write(root, 'tests/Orchideskit.Tests/BadTests.cs', snippet)
                violations = check_repository(root, ceilings={}, allowlist=set())
                self.assertEqual(len(violations), 1)
                self.assertIn(rule_name, violations[0])

    def test_bin_and_obj_directories_are_ignored(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._write(root, 'src/Orchideskit/obj/Generated.cs', '#pragma warning disable CS0168\n' * 900)
            self._write(root, 'src/Orchideskit/bin/Generated.cs', '#pragma warning disable CS0168\n' * 900)
            self.assertEqual(check_repository(root, ceilings={}, allowlist=set()), [])
