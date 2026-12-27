import unittest

from security import checks_for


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
