## Behavior, tier, and acceptance criteria

<!-- Uncertainty tier: Tier 1 (mechanical) / Tier 2 (standard feature — Spec Gate) / Tier 3 (high risk — full review). -->
<!-- For milestone work, link the story and note whether the coordinator will update the plan on integration. -->
<!-- What should the user observe? What must stay unchanged? -->
- Tier:
- Story / scope:
- Observable behavior & unchanged invariants:

## Specification & verification

<!-- Name the readable spec/contract tests (and observed Red failure before implementation, or explain why Red does not apply). -->
- Spec tests (Red before implementation):
- Spec tests (Green, unchanged):
- Full verification (`dotnet format`, `code_health.py`, `dotnet build -warnaserror`, `dotnet test` passed/failed/skipped, `scripts/security.py`):
- Native AOT `--smoke-check`, desktop checks, and anything not verified:

## Review of safeguards

<!-- Map any retired, consolidated, or modified legacy tests (`Retired test -> Replaced by`), and call out any changes to analyzers, code-health limits, Semgrep rules, CI, or agent rules. Write 'None' if unchanged. -->
