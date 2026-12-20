# Testing Workflow

This document describes the testing strategy and workflow for the project. Testing is integral to development—tests must pass before moving forward.

## Testing Orchestration

This project uses Sonnet as the manager for testing work, delegating to agents (see PROGRAMMING_WORKFLOW.md for the full model roles):

- **Sonnet (manager)**: Orchestrates testing tasks, determines strategy, routes to agents, synthesizes results. Never writes or runs tests directly; all test work goes through agents in the background so the manager stays available for user input
- **Haiku agents** (general-purpose, Explore): Simple tests, finding existing test patterns and utilities, routine test validation
- **Sonnet agents** (general-purpose): Moderate and complex unit/integration tests, coverage validation
- **Opus agent** (Plan): Complex testing strategies, edge case coverage for difficult scenarios, performance testing approaches (highest tier used)
- **Workflow stages**: Test creation and test review may run as stages of a small Workflow tool script (see PROGRAMMING_WORKFLOW.md, "Using the Workflow Tool"). Review always runs before tests, and the same token rule applies

**Testing workflow routing**:
- Simple feature tests → Haiku (general-purpose)
- Complex feature tests → Sonnet (general-purpose)
- Finding test patterns → Haiku (Explore)
- Complex edge cases → Opus (Plan)
- Performance/stress testing → Opus (Plan)
- Integration test strategy → Opus (Plan)
- Code review testing validation → Haiku (routine) or Sonnet (complex)

## Testing Principles

- **Test-first thinking**: Consider testing requirements before implementation
- **Robust coverage**: Tests must be meaningful and cover edge cases, not just happy paths
- **Fail before pass**: Tests should validate actual behavior, not just execute code
- **Progressive validation**: Test each step before moving to the next
- **No workarounds**: If a test fails, fix the issue or test—don't skip it

## Where Tests Run

- **Dev builds: tested and run locally.** All per-step and feature testing during development runs on the local machine. Nothing in dev is tested or run on GitHub (no GitHub Actions runs for dev work).
- **Releases: tested locally, then a final check on GitHub.** The release build is tested locally first (full automated suite via the release script, plus all human test plans for the release). Then the package is uploaded to a draft GitHub release and a GitHub Actions workflow on a Windows runner runs the final check (checksum, `--selftest`, prebuilt test suite) against the packaged files. It is published only if that passes. GitHub is never used to test or run dev work. See RELEASE_WORKFLOW.md.

The same test scripts are used in both places.

## Test Scripts and Human Test Plans

**Every feature gets a testing script.** Anything that can be automated must be automated in a script that can be re-run at any time (and by the release script).

**Anything that cannot be automated becomes a human test plan.** Examples: visual appearance, usability, hardware or device behavior, third-party sign-ins, installer/update experience on a real machine.

### Test scripts

- One or more scripts per feature, created with the feature and kept in the solution folder (e.g., `tests/`)
- Each script is repeatable, reports pass/fail clearly, and exits non-zero on failure
- Scripts write diagnostic output to a log (per the CLAUDE.md diagnostic data rule)
- Agents create the scripts (Haiku for simple features, Sonnet for complex ones, Opus designs the strategy for difficult cases)

### Human test plans

- One single living guide, `tests/human/TEST-GUIDE.txt` (plain text, readable in Notepad), rewritten for the feature (or release) currently under test. The human plan content lives in that file; old guides are not kept (git history has them)
- It includes: feature and GitHub issue number, purpose, prerequisites/setup, numbered steps with exact paths/commands to type and what to click, an EXPECTED result for each step, and a results table (pass/fail and notes) at the end
- **Format rule (always a clear step-by-step guide):** the guide has these sections in order: how to use it, what you need (exact paths and commands), numbered STEPs, then the results table. Each STEP is split into lettered single actions (a, b, c...), one action per line, followed by an EXPECT line saying what should be seen. No dense paragraphs. Setup steps are marked "not a test" and stay out of the results table
- Written in plain language so the user can follow it without reading code. It is linked into the test project so it shows in Visual Studio, and is written when the feature is built, not later
- Agents write the plan; the **user** performs it and reports results
- Before a release, every human test plan item for the release must be marked passed by the user, or the user must explicitly approve releasing without it
- Anything a script covers is not repeated in the human plan; the human plan only holds what scripts cannot do

### Per-feature rule

A feature is not complete until:
1. Its test scripts exist and pass
2. Its human test plan exists (if any part needs a human)
3. The split is documented: what the scripts cover and what the human plan covers

## Testing Phases

### 1. Planning Phase Tests

When creating an architecture or design plan:

**What to test**:
- Does the design handle identified requirements?
- Are edge cases covered?
- Does it follow project patterns?
- Can it scale with current constraints?

**How to validate**:
- Review design against acceptance criteria
- Walk through complex scenarios
- Identify integration points and test compatibility
- Document assumptions and test them

**Pass criteria**: Design reviewed and approved against requirements

### 2. Feature Implementation Tests

When building new features:

**Unit Tests** (test-first):
- Write tests before or alongside implementation
- Each function/component tested in isolation
- Cover happy path, error cases, edge cases
- Validate return values, side effects, state changes

**Integration Tests**:
- Test how components work together
- Validate data flow between modules
- Test with dependencies (databases, APIs, file systems)
- Verify state consistency across components

**Pass criteria**: All unit and integration tests pass locally

### 3. Code Review Tests

When reviewing code:

**Structural tests**:
- Does code follow project patterns?
- Are naming conventions consistent?
- Is code readable and maintainable?
- Are there code smells or anti-patterns?

**Behavioral tests**:
- Does the code do what it claims?
- Are error cases handled?
- Are there potential null pointer/type errors?
- Does it break any existing tests?

**Testing strategy tests**:
- Are tests present and meaningful?
- Do tests validate behavior, not just execute?
- Are edge cases tested?
- Is coverage adequate for the code?

**Review sign-off record**: every review writes `reviews/<yyyy-mm-dd>-<scope>-<shortsha>.md` with `Reviewed-Commit: <full sha>`, `Reviewer: <agent type/model>`, `Verdict: APPROVED` or `Verdict: BLOCKED`, findings, and fixes. The release script requires an APPROVED record for the release commit (see RELEASE_WORKFLOW.md).

**Pass criteria**: No blockers identified; any concerns addressed or documented

### 4. Debugging Tests

When fixing bugs:

**Reproduction test**:
- Create a failing test that reproduces the bug
- Verify the test fails with current code
- Document expected vs. actual behavior

**Validation test**:
- Fix the bug
- Verify the reproduction test now passes
- Run full test suite to catch regressions
- Add additional tests for related edge cases

**Pass criteria**: Bug reproduction test passes; no new failures introduced

### 5. Integration Tests

When integrating features or components:

**System integration**:
- Do new features integrate cleanly with existing code?
- Is data flow correct across boundaries?
- Are there any race conditions or timing issues?
- Does the system perform adequately?

**Regression testing**:
- Run full test suite
- Verify no existing functionality broken
- Check for performance degradation

**User workflow testing**:
- Test realistic user scenarios
- Verify end-to-end workflows function correctly
- Identify any missing pieces

**Pass criteria**: Full test suite passes; no regressions detected

## Test Types by Component

### Business Logic / Utilities
- **Unit tests**: Validate function outputs, edge cases, error handling
- **Property-based tests** (if applicable): Generate test cases to find edge cases
- **Snapshot tests**: For complex output validation

### Data Models / State Management
- **Unit tests**: Validation rules, state transitions, immutability
- **Integration tests**: Persistence, retrieval, consistency
- **Migration tests** (if applicable): Data integrity through schema changes

### APIs / Endpoints
- **Unit tests**: Request/response handling, validation
- **Integration tests**: Full request flow, authentication, error responses
- **Contract tests**: API contracts with consumers

### UI Components
- **Unit tests**: Component rendering, prop handling, state changes
- **Integration tests**: Component interactions, data binding
- **Visual tests**: Appearance consistency (if applicable)
- **Accessibility tests**: ARIA attributes, keyboard navigation (if applicable)

### Database / Persistence
- **Unit tests**: Query correctness, data integrity constraints
- **Integration tests**: Transactions, concurrent access, rollback behavior
- **Migration tests**: Schema changes without data loss

## Testing in the Orchestration Workflow

**Planning phase** (Plan agent):
- Validates design with scenario testing
- Identifies test requirements for implementation

**Implementation phase** (general-purpose agent):
- Creates and runs unit/integration tests
- Validates implementation against tests
- Tests must pass before marking complete

**Code review phase** (Explore + general-purpose agents):
- Validates test coverage and quality
- Ensures tests are meaningful, not just passing
- Checks for missing edge cases

**Debugging phase** (general-purpose or Plan agent):
- Creates reproduction test for the bug
- Validates fix with reproduction test
- Runs full suite for regressions

## Testing Agent Routing

When Sonnet (manager) receives a testing task, it routes based on complexity and type:

| Testing Task | Complexity | Primary Agent (Model) | Secondary Agents |
|--------------|-----------|----------------------|------------------|
| Unit tests for feature | Simple | general-purpose (Haiku) | Explore (Haiku) |
| Unit tests for feature | Complex | general-purpose (Sonnet) | Explore (Haiku) |
| Integration test strategy | High | Plan (Opus) | None |
| Edge case coverage planning | High | Plan (Opus) | Explore (Haiku) |
| Performance/stress testing | High | Plan (Opus) | general-purpose (Sonnet) |
| Test pattern discovery | Routine | Explore (Haiku) | None |
| Code review test validation | Routine | general-purpose (Haiku) | None |
| Code review test validation | Complex | general-purpose (Sonnet) | None |
| Bug reproduction test | Simple | general-purpose (Haiku) | Explore (Haiku) |
| Debugging complex failure | Difficult | Plan (Opus) | Explore (Haiku) |

If a Haiku agent's tests are weak or failing, escalate to Sonnet; never above Opus.

**Sonnet's testing role**:
- Analyzes test requirements
- Routes to appropriate agent(s)
- Ensures tests are created before moving forward
- Validates all tests pass before marking complete
- Synthesizes testing strategy across components

## Test Execution Rules

1. **Tests must pass locally** before pushing/merging
2. **Full test suite** runs on every significant change
3. **New code** requires tests—no untested implementation
4. **Bug fixes** require a reproduction test
5. **Tests should run fast**—if tests are slow, investigate
6. **Flaky tests** are treated as failures—fix or remove

## Test Coverage Goals

- **Business logic**: 80%+ coverage
- **Critical paths**: 90%+ coverage
- **UI components**: 60%+ coverage (event handlers, state changes)
- **Utilities**: 90%+ coverage

Coverage is a metric, not a goal—focus on meaningful tests over coverage percentage.

## When Tests Fail

1. **Identify root cause**: Is it a code bug, test bug, or environment issue?
2. **Fix the issue**: Don't modify tests to make them pass; fix the code
3. **Validate the fix**: Ensure the test now passes and no regressions
4. **Document**: Note why the test was important if not obvious

If a test seems wrong, discuss with the team before removing it.

## Tools and Commands

- **Run all tests (Windows)**: `powershell -File tests\run-tests.ps1` (or Test Explorer in Visual Studio). Builds `INVedit.sln`, runs `dotnet test`, runs the release-script self-tests, writes `tests/logs/<timestamp>.log`, exits non-zero on any failure or if zero tests ran
- **Run tests for a file/class**: `dotnet test tests/INVedit.Tests --filter "FullyQualifiedName~NbtRoundTripTests"`
- **Run with coverage**: `dotnet test tests/INVedit.Tests --collect:"XPlat Code Coverage"`
- **Release script self-tests only**: `powershell -File tests\release\release.selftests.ps1`
- **Headless app self-test**: `INVedit.exe --selftest --log selftest.log` (exit 0 = pass)
- **Debug a failing test**: Visual Studio Test Explorer "Debug", or read `tests/logs/<timestamp>.log`
- "Locally" means anywhere except GitHub. All tests and test scripts live under `tests/` and are shown in the Visual Studio test project.

## Testing Checklist

Before marking work complete:
- [ ] Every feature has a testing script
- [ ] Anything needing a human has a human test plan
- [ ] All new code has tests
- [ ] All tests pass locally
- [ ] Edge cases are covered
- [ ] Error paths are tested
- [ ] No existing tests were broken
- [ ] Code review comment addressed testing

## Common Pitfalls

**Over-mocking**: Tests that mock everything become brittle. Test real behavior when possible.

**Assertion soup**: Tests with many assertions test multiple things. Keep assertions focused.

**Flaky tests**: Tests that pass/fail randomly. Investigate timing, randomness, or environment issues.

**Testing implementation details**: Tests break when refactoring. Test behavior, not internals.

**Skipped tests**: Remove `skip`, `xit`, `fit` before committing. Skipped tests hide issues.

## Integration with Development Workflow

Testing is not optional—it's part of the development process:

1. **Plan** → Identify test requirements (via Plan agent if complex)
2. **Implement** → Write tests alongside code (Haiku for simple, Sonnet for complex)
3. **Review** → Code review comes first; no tests are run until the code has been reviewed and review issues fixed. Also validate test quality and coverage (Haiku routine, Sonnet complex)
4. **Run tests** → Only after review passes
5. **Debug** → Create reproduction tests (Haiku simple, Sonnet moderate, Opus difficult)
6. **Verify** → All tests pass before moving forward (Sonnet manages)

Every step must be validated with tests before proceeding to the next.

## Testing Orchestration Examples

### Simple Feature Implementation
```
User: "Add a date-format helper"
  ↓
Sonnet (manager): Simple task → routes to general-purpose (Haiku)
  Haiku creates unit tests for the helper
  Tests pass locally
  ↓
Sonnet: Synthesis → Feature ready, all tests passing
```

### Complex Edge Case Coverage
```
User: "Handle all payment failure scenarios"
  ↓
Sonnet (manager): Complex test strategy needed → routes to Plan (Opus)
  Plan agent designs edge cases and testing approach
  ↓
Sonnet (manager): Routes to general-purpose (Sonnet) for implementation
  Sonnet creates all tests per Plan's design
  All tests pass
  ↓
Sonnet: Synthesis → Comprehensive coverage verified
```

### Debugging Test Failure
```
User: "Payment test is failing intermittently"
  ↓
Sonnet (manager): Is this a flaky test or code bug?
  Routes to Explore (Haiku) to find existing tests
  Routes to general-purpose (Sonnet) to analyze failure
  ↓
If difficult: Routes to Plan (Opus) for root cause analysis
  ↓
Sonnet: Synthesis → Root cause identified, fix validated with tests
```

### Integration Test Strategy
```
User: "How do we test the entire order flow?"
  ↓
Sonnet (manager): High complexity → routes to Plan (Opus)
  Plan agent designs integration test strategy
  Identifies test scenarios, data setup, verification points
  ↓
Sonnet (manager): Routes to general-purpose (Sonnet) for implementation
  Sonnet creates integration tests per Plan's design
  All tests pass
  ↓
Sonnet: Verification → Full workflow validated end-to-end
```
