"""Deterministic code-health and anti-tampering guardrails."""

import argparse
from pathlib import Path
import re
import sys

# Default caps enforced on all new and refactored files.
PROD_CS_LIMIT = 400
PROD_AXAML_LIMIT = 350
TEST_CS_LIMIT = 600

# Ratcheted ceilings for legacy files only. Files may shrink, never grow past their ceiling.
LEGACY_LINE_CEILINGS = {
    'src/Orchideskit/MainWindow.axaml': 434,
    'tests/Orchideskit.Tests/CollectionWindowTests.cs': 4867,
    'tests/Orchideskit.Tests/CollectionWindowStylesTests.cs': 1215,
    'tests/Orchideskit.Tests/OrchidStoreTests.cs': 1105,
    'tests/Orchideskit.Tests/CollectionWindowTimelineTests.cs': 803,
}

# Explicit human-approved suppression allowlist: {(rel_posix_path, rule_name)}.
SUPPRESSION_ALLOWLIST: set[tuple[str, str]] = set()

FORBIDDEN_PATTERNS = [
    ('pragma-disable', re.compile(r'^\s*#pragma\s+warning\s+disable\b')),
    ('suppress-message', re.compile(r'^\s*\[(?:global::)?(?:System\.Diagnostics\.CodeAnalysis\.)?SuppressMessage\b')),
    ('nosem-comment', re.compile(r'(?://|/\*)\s*.*\bnosem(?:grep)?\b', re.IGNORECASE)),
    ('skipped-test', re.compile(r'^\s*\[(?:Fact|Theory)\s*\([^]]*\bSkip\s*=')),
]


def iter_source_files(root: Path):
    for top in ('src', 'tests'):
        base = root / top
        if not base.is_dir():
            continue
        for path in sorted(base.rglob('*')):
            if not path.is_file():
                continue
            parts = path.relative_to(root).parts
            if 'bin' in parts or 'obj' in parts:
                continue
            if path.suffix in ('.cs', '.axaml'):
                yield path


def line_limit_for(rel_path: str) -> int | None:
    if rel_path in LEGACY_LINE_CEILINGS:
        return LEGACY_LINE_CEILINGS[rel_path]
    if rel_path.startswith('src/') and rel_path.endswith('.cs'):
        return PROD_CS_LIMIT
    if rel_path.startswith('src/') and rel_path.endswith('.axaml'):
        return PROD_AXAML_LIMIT
    if rel_path.startswith('tests/') and rel_path.endswith('.cs'):
        return TEST_CS_LIMIT
    return None


def check_repository(root: Path, ceilings: dict[str, int] | None = None,
                     allowlist: set[tuple[str, str]] | None = None) -> list[str]:
    active_ceilings = LEGACY_LINE_CEILINGS if ceilings is None else ceilings
    active_allowlist = SUPPRESSION_ALLOWLIST if allowlist is None else allowlist
    violations: list[str] = []

    for path in iter_source_files(root):
        rel = path.relative_to(root).as_posix()
        text = path.read_text(encoding='utf-8')
        lines = text.splitlines()
        limit = active_ceilings.get(rel)
        if limit is None:
            limit = line_limit_for(rel)
        if limit is not None and len(lines) > limit:
            violations.append(f'{rel}: {len(lines)} lines exceeds limit of {limit}.')

        if path.suffix == '.cs':
            for line_no, line in enumerate(lines, start=1):
                for rule_name, pattern in FORBIDDEN_PATTERNS:
                    if pattern.search(line) and (rel, rule_name) not in active_allowlist:
                        violations.append(
                            f'{rel}:{line_no}: forbidden {rule_name} suppression/skip found.')

    return violations


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, default=Path('.'), help='repository root directory')
    args = parser.parse_args()
    violations = check_repository(args.root.resolve())
    if violations:
        for violation in violations:
            print(f'ERROR: {violation}', file=sys.stderr)
        return 1
    print('Code health checks passed.')
    return 0


if __name__ == '__main__':
    sys.exit(main())
