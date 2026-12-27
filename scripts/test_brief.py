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
