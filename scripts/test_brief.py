import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


SCRIPT = Path(__file__).with_name('brief.py').resolve()
ROADMAP = """# Roadmap

## Active milestone

[M8.2 — Workspace](current.md#handoff)

## Previous

[History](old.md#handoff)
"""
HANDOFF = """## Handoff

**Next** → review M8.2-12.

Keep the draft."""
ROW = '| Browse | [M8.2-12 Find](#find) | Ready | M8.2-11 |'
CHECKS = """## Stories and acceptance checks

- Keep keyboard focus.
- Test both themes."""
STORY = """### M8.2-12 Find

- [ ] Show the latest save."""
DECISION = '| D33 | All | Keyboard support. |'
LINKED = '| D95 | M8.2-11 | [Store IDs](#d95-session-ids). |'
DETAIL = """#### D95 Session IDs

Preserve IDs on edits."""
PLAN = f"""# Workspace

## Backlog

### Implementation backlog

| Phase | Story | State | Needs |
| --- | --- | --- | --- |
{ROW}
| Browse | [M8.2-V03a Filter](#filter) | Done | M8.2-12 |

{CHECKS}

### M8.2-11 Record

Keep the save atomic.

{DETAIL}

{STORY}

### M8.2-V03 Filter group

#### M8.2-V03a Filter

- [x] One match.

## Decision log

| ID | Applies to | Decision and reason |
| --- | --- | --- |
{DECISION}
{LINKED}

## Session log

### M8.2-12 review

{ROW}
{DECISION}

#### D95 history

Old notes.

{HANDOFF}

### M8.2-12 verification

Archived evidence.
"""

FILTER_ROW = '| Browse | [M8.2-V03a Filter](#filter) | Backlog | M8.2-12, [M7-01](old.md#start) |'
FILTER = """#### M8.2-V03a Filter

Decisions D95, D33, D95. Keep the existing layout.
Checks C03, C01, C03.
References [Design](../design/README.md#filters), [Source](../../src/Filter.cs#L12-L18), [Spec](../../tests/FilterTests.cs).

- [ ] One match."""
FOCUS = '- C01 Keep keyboard focus.'
RETRY = '- C03 Retry after a failed save.'
LIVE_HANDOFF = """## Handoff

**M8.2 scope approved · Planning only.** Next → review M8.2-12.
Implementation requires separate spec approval."""
CONTEXT_PLAN = f"""# Workspace

## Backlog

| Phase | Story | State | Needs |
| --- | --- | --- | --- |
{ROW}
{FILTER_ROW}

## Stories and acceptance checks

Shared across views.

{FOCUS}
- C010 Check both themes.
{RETRY}

{STORY}

Decisions D330.
Checks none.

{DETAIL}

### M8.2-V03 Filter group

{FILTER}

## Decision log

| ID | Applies to | Decision and reason |
| --- | --- | --- |
{DECISION}
| D330 | M8.2-V03a | Old layout. |
{LINKED}

## Session log

### M8.2-V03a review

{FILTER_ROW}
{FOCUS}
{DECISION}

{LIVE_HANDOFF}

### M8.2-12 verification

Archived evidence.
"""


class BriefTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=os.environ.get('ArtifactsPath'))
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        docs = self.root / 'docs/milestones'
        docs.mkdir(parents=True)
        self.roadmap = docs / 'README.md'
        self.plan = docs / 'current.md'
        self.roadmap.write_text(ROADMAP, encoding='utf-8')
        self.plan.write_text(PLAN, encoding='utf-8')
        (docs / 'old.md').write_text('## Handoff\n\nObsolete.', encoding='utf-8')

    def brief(self, *args, encoding='utf-8'):
        return subprocess.run([sys.executable, SCRIPT, *args], cwd=self.root,
                              capture_output=True, encoding='utf-8',
                              env=dict(os.environ, PYTHONIOENCODING=encoding))

    def assert_error(self, label, *args):
        result = self.brief(*args)
        self.assertNotEqual(result.returncode, 0)
        self.assertEqual(result.stdout, '')
        self.assertIn(label, result.stderr)
        self.assertNotIn('Traceback', result.stderr)

    def test_handoff_stops_before_archived_evidence(self):
        result = self.brief()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(result.stdout, f'docs/milestones/current.md\n\n{HANDOFF}\n')

    def test_handoff_stops_at_every_heading_depth(self):
        for depth in range(1, 7):
            with self.subTest(depth=depth):
                plan = PLAN.replace('### M8.2-12 verification', '#' * depth + ' Evidence')
                self.plan.write_text(plan, encoding='utf-8')
                self.assertEqual(self.brief().stdout, f'docs/milestones/current.md\n\n{HANDOFF}\n')

    def test_redirected_output_preserves_unicode_with_a_legacy_default_encoding(self):
        result = self.brief(encoding='ascii')
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(HANDOFF, result.stdout)

    def test_explicit_requests_return_only_live_excerpts_in_argument_order(self):
        result = self.brief('M8.2-12', 'D33', 'D95', 'checks')
        self.assertEqual(result.returncode, 0, result.stderr)
        expected = [ROW, STORY, DECISION, LINKED, DETAIL, CHECKS]
        self.assertEqual(result.stdout, '\n\n'.join(expected) + '\n')

    def test_lettered_story_under_a_group(self):
        result = self.brief('M8.2-V03a')
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(result.stdout, '| Browse | [M8.2-V03a Filter](#filter) | Done | M8.2-12 |\n\n'
                                        '#### M8.2-V03a Filter\n\n- [x] One match.\n')

    def test_missing_or_ambiguous_active_link_never_falls_back_to_other_sections(self):
        for replacement in ('', '[Other](old.md#handoff) [Current](current.md#handoff)',
                            '[Outside](../elsewhere.md#handoff)', ROADMAP):
            with self.subTest(replacement=replacement):
                roadmap = ROADMAP.replace('[M8.2 — Workspace](current.md#handoff)', replacement)
                self.roadmap.write_text(roadmap, encoding='utf-8')
                self.assert_error('Active milestone')

    def test_missing_plan_and_missing_or_ambiguous_handoff(self):
        self.plan.unlink()
        self.assert_error('current.md')
        for handoff in ('', '## Handoff', HANDOFF + '\n' + HANDOFF):
            with self.subTest(handoff=handoff):
                self.plan.write_text(PLAN.replace(HANDOFF, handoff), encoding='utf-8')
                self.assert_error('Handoff')

    def test_rejects_partial_ids_and_missing_rows_without_partial_output(self):
        for key in ('M8.2-1', 'D3', 'M8.2-11', 'M8.2-V03', 'history'):
            with self.subTest(key=key):
                self.assert_error(key, 'checks', key)

    def test_missing_or_ambiguous_excerpts_do_not_fall_back_to_history(self):
        for key, block in (('M8.2-12', STORY), ('M8.2-12', ROW), ('D33', DECISION),
                           ('D95', DETAIL), ('checks', CHECKS)):
            for replacement in ('', block + '\n' + block):
                with self.subTest(key=key, block=block, replacement=replacement):
                    self.plan.write_text(PLAN.replace(block, replacement, 1), encoding='utf-8')
                    self.assert_error(key, key)

    def write_context(self):
        self.plan.write_text(CONTEXT_PLAN, encoding='utf-8')
        for name in ('docs/design/README.md', 'src/Filter.cs', 'tests/FilterTests.cs'):
            path = self.root / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(b'\xffNot UTF-8. Only the link belongs in the brief.')

    def test_context_prints_only_declared_checks_and_decisions_once_in_first_use_order(self):
        self.write_context()
        result = self.brief('M8.2-V03a', 'context', encoding='ascii')
        self.assertEqual(result.returncode, 0, result.stderr)
        expected = ['docs/milestones/current.md', FILTER_ROW, FILTER, RETRY + '\n' + FOCUS,
                    LINKED, DETAIL, DECISION, LIVE_HANDOFF.replace('## Handoff', '## Active milestone handoff')]
        self.assertEqual(result.stdout, '\n\n'.join(expected) + '\n')

    def test_context_checks_none_keeps_the_story_decision_and_current_next_action(self):
        self.write_context()
        result = self.brief('M8.2-12', 'context')
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(ROW, result.stdout)
        self.assertIn(STORY, result.stdout)
        self.assertIn('| D330 | M8.2-V03a | Old layout. |', result.stdout)
        self.assertIn('Next → review M8.2-12.', result.stdout)
        self.assertNotIn('- C0', result.stdout)
        self.assertNotIn(DECISION, result.stdout)
        self.assertNotIn(DETAIL, result.stdout)

    def test_context_requires_complete_check_and_decision_declarations(self):
        self.write_context()
        for declaration, malformed in (('Checks C03, C01, C03.', 'Checks C03, broken.'),
                                       ('Decisions D95, D33, D95.', 'Decisions D95, broken.')):
            for replacement in ('', malformed):
                with self.subTest(declaration=declaration, replacement=replacement):
                    self.plan.write_text(CONTEXT_PLAN.replace(declaration, replacement), encoding='utf-8')
                    self.assert_error(declaration.split()[0], 'M8.2-V03a', 'context')

    def test_context_rejects_missing_or_ambiguous_live_targets_without_partial_output(self):
        self.write_context()
        for label, block in (('C01', FOCUS), ('D33', DECISION), ('D95', DETAIL),
                             ('M8.2-V03a', FILTER_ROW), ('Handoff', LIVE_HANDOFF)):
            for replacement in ('', block + '\n' + block):
                with self.subTest(label=label, replacement=replacement):
                    self.plan.write_text(CONTEXT_PLAN.replace(block, replacement, 1), encoding='utf-8')
                    self.assert_error(label, 'M8.2-V03a', 'context')

    def test_context_identifies_missing_reference_files_and_recovers_after_repair(self):
        self.write_context()
        for name in ('docs/design/README.md', 'src/Filter.cs', 'tests/FilterTests.cs'):
            with self.subTest(name=name):
                path = self.root / name
                path.unlink()
                try:
                    self.assert_error(path.name, 'M8.2-V03a', 'context')
                finally:
                    path.touch()
        result = self.brief('M8.2-V03a', 'context')
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(FILTER, result.stdout)

    def test_context_requires_exactly_one_story_before_it(self):
        self.write_context()
        for args in (('context',), ('D33', 'context'), ('M8.2-12', 'context', 'checks')):
            with self.subTest(args=args):
                self.assert_error('STORY context', *args)
