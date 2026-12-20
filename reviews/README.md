# Review sign-off records

Each code review writes one file here named `<yyyy-mm-dd>-<scope>-<shortsha>.md` (this README is ignored by the release script) with these lines, one per line, exact keys:

```
Reviewed-Commit: <full 40-character sha>
Reviewer: <agent type/model>
Verdict: APPROVED
```

`Verdict:` must be exactly `APPROVED` or `BLOCKED` (not both). Findings and fixes follow in free text.

`release/release.ps1` accepts a record when it is APPROVED and names HEAD, or an ancestor of HEAD with only changes under `reviews/`, `memory/`, or `tests/human/` since. Any other code change needs a new review. Commit the record before releasing (the tree must be clean).
