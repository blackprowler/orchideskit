## Behavior, tier, and acceptance criteria

<!-- Tier 1 (routine) / Tier 2 (standard feature) / Tier 3 (high risk, independent technical review and both platforms). -->
<!-- For milestone work, link the story and note whether the coordinator will update the plan on integration. -->
<!-- What should the user observe? What must stay unchanged? -->
- Tier:
- Story / scope:
- Observable behavior & unchanged invariants:
<!-- Link any product or design decisions and significant UI walkthroughs here. -->

## Specification & verification

<!-- Name the readable spec/contract tests (and observed Red failure before implementation, or explain why Red does not apply). -->
- Spec tests (Red before implementation):
- Spec tests (Green, unchanged):
- Full verification (`dotnet format`, `code_health.py`, `dotnet build -warnaserror`, `dotnet test` passed/failed/skipped, `scripts/security.py`):
- Native AOT `--smoke-check`, desktop checks, and anything not verified:
<!-- For Tier 3, record the independent reviewer, reviewed revision or diff, findings and resolution. -->

## Review of safeguards

<!-- Map any retired, consolidated, or modified legacy tests (`Retired test -> Replaced by`), and call out any changes to analyzers, code-health limits, Semgrep rules, CI, or agent rules. Write 'None' if unchanged. -->
