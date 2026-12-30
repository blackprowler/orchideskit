# D153 Reuse the local verification build

Tier 3 engineering proposal for [full verification](../README.md#full-verification).

Keep the locked restore, format check, warnings-as-errors build, suite and report
checks in order. Only after they pass may the final security step reuse that
build for ordinary code checks. Give that invocation a single-use receipt tied
to its fresh scratch directory. Keep Gitleaks, workflow checks and Semgrep.
Do not expose a skip option or trust the presence of build outputs.

Standalone checks, explicit `--base` (including `HEAD`) and `--full` keep their
existing build rules. A forced locked restore can change build inputs, so
dependency and full scans still audit, scan lock files and build again before
Semgrep. Leave CI unchanged.

Missing or unrelated evidence must never suppress a build. Keep failures
visible, stop at the failing step and clean up the run on either outcome.
To roll back, remove the handoff and resume building for every selected code
check. No data migration is needed.
