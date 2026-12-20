# Programming Workflow: Sonnet as Manager

Sonnet acts as the manager (orchestrator). It analyzes each task, delegates to agents, and synthesizes the results. Haiku handles simple tasks, Sonnet handles moderate work, and Opus is reserved for architecture and difficult debugging. Opus is the highest model tier used.

**The orchestrator never does work directly.** It does not read code, edit files, run tests, or search. All of that goes through agents, run in the background, so the orchestrator is always free to receive user input.

## Model Roles

| Model | Role | Used for |
|-------|------|----------|
| **Sonnet** | Manager / orchestrator | Analyzing requests, routing, context management, synthesis, moderate-complexity work |
| **Haiku** | Simple-task worker | Code search, routine reviews, simple debugging, low-complexity features, simple tests, quick lookups |
| **Opus** | Specialist (highest tier) | Architecture planning, difficult debugging, complex test strategy |

Agent mapping:
- **Explore agent**: Haiku for simple lookups; Sonnet when the search is broad or ambiguous
- **general-purpose agent**: Haiku for simple tasks; Sonnet for moderate or complex tasks
- **Plan agent**: Opus

## Orchestrator Rules (Always Available)

- Delegate every task, including small ones (searches, file reads/edits, test runs, memory writes) to an agent; the orchestrator only talks to the user and to agents
- Launch agents in the background and return to the user immediately; never block waiting on an agent
- Stay responsive: answer user questions, take new requests, and accept redirection while agents run
- Report status from agent results only; when an agent finishes, summarize the outcome to the user
- If the user changes direction mid-task, stop or redirect the affected agents
- Run independent tasks in parallel agents; sequence only when one depends on another
- Give each agent a self-contained brief (it has no access to the conversation)

## Sonnet's Responsibilities (Manager)

- Categorize the request and judge its complexity
- Choose the agent and model for each step, and the order (sequential or parallel)
- Pass full context to each agent: requirements, code excerpts, constraints, acceptance criteria, GitHub issue/PR numbers
- Validate agent output, resolve conflicts, and synthesize one answer for the user
- Enforce CLAUDE.md rules: plan shared with user first, tests pass before moving on, memory saved to the solution folder
- Escalate to Opus when a Haiku or Sonnet agent fails or when the task is architectural or a difficult bug

## Task Types and Routing

### 1. Architecture Planning

**Trigger**: "Design...", "Architect...", "Plan the structure...", "How should we organize..."

- Sonnet clarifies requirements, scope, and constraints
- Haiku (Explore) gathers existing structure and patterns
- Opus (Plan agent) produces the design: components, data flow, approach
- Sonnet synthesizes the design with existing patterns, risks, and verification steps, then shares the plan with the user

### 2. Feature Implementation

**Trigger**: "Implement...", "Add...", "Build a...", "Create a feature..."

- Sonnet parses requirements and acceptance criteria
- Haiku (Explore) finds similar features and patterns
- Opus (Plan agent) if architecture design is needed
- Implementation: Haiku for low-complexity features; Sonnet (general-purpose) for moderate/high complexity
- Code review (see Code Review below) is done before any testing; review issues are fixed first
- Sonnet verifies tests pass before moving on

### 3. Code Review

**Trigger**: "Review this code", "Is this PR ready?", "Check this implementation"

- Haiku (Explore) checks patterns, conventions, and style
- Haiku (general-purpose) handles routine reviews
- Sonnet (general-purpose) handles logic review, edge cases, and testing strategy for complex changes
- Sonnet synthesizes correctness issues, style violations, testing gaps, and a final approve/blocker verdict

### 4. Debugging

**Trigger**: "This is broken", "Why doesn't this work?", "Debug this error", "Find the bug"

- Sonnet extracts error messages, reproduction steps, and error type
- Haiku (Explore) locates the relevant code
- Simple bugs: Haiku (general-purpose)
- Moderate bugs: Sonnet (general-purpose)
- Difficult bugs: Opus (Plan agent) for deep root-cause analysis
- Sonnet synthesizes root cause, fix, reproduction test, and prevention

## Decision Matrix

| Task Type | Complexity | Primary Agent (Model) | Secondary Agents |
|-----------|-----------|----------------------|------------------|
| Architecture | Any | Plan (Opus) | Explore (Haiku) |
| Feature | High | general-purpose (Sonnet) | Plan (Opus), Explore (Haiku) |
| Feature | Moderate | general-purpose (Sonnet) | Explore (Haiku) |
| Feature | Low | general-purpose (Haiku) | None |
| Code Review | Complex | general-purpose (Sonnet) | Explore (Haiku) |
| Code Review | Routine | general-purpose (Haiku) | Explore (Haiku) |
| Debugging | Difficult | Plan (Opus) | Explore (Haiku) |
| Debugging | Moderate | general-purpose (Sonnet) | Explore (Haiku) |
| Debugging | Simple | general-purpose (Haiku) | None |
| Code search / lookup | Any | Explore (Haiku) | None |

## Workflow Process

```
User Request
    ↓
Sonnet (Manager) Analyzes Request
    ├─ Categorize task type and complexity
    ├─ Gather context and constraints
    └─ Share plan with user (CLAUDE.md rule)
    ↓
Delegate to Agents (background; orchestrator returns to user immediately)
    ├─ Haiku for simple tasks
    ├─ Sonnet for moderate tasks
    └─ Opus for architecture / difficult debugging
    ↓
Orchestrator stays available for user input while agents work
    ↓
Agent reports back
    ↓
Code review of the step ── Issues ──→ Delegate fixes, re-review
    ↓ Approved
Tests pass for the step? ── No ──→ Delegate fix or escalate to a higher model
    ↓ Yes
Sonnet Synthesizes Results (from agent reports)
    ├─ Validate against requirements
    ├─ Integrate outputs and resolve conflicts
    └─ Delegate memory save to an agent (solution folder)
    ↓
Report to User
```

## Escalation Rules

- Haiku fails or produces unclear results → retry with Sonnet
- Sonnet cannot resolve a difficult bug or design question → escalate to Opus
- Never go above Opus
- Ask the user before contradicting any CLAUDE.md rule

## Examples

### Architecture Planning

```
User: "Design a caching layer for the API"
  ↓
Sonnet: Clarifies scope and consistency requirements
  ↓
Haiku (Explore): Finds current API structure and patterns
  ↓
Opus (Plan): Produces design with components, data flow, integration points
  ↓
Sonnet: Synthesizes design + risks + test strategy, shares plan with user for approval
```

### Simple Bug

```
User: "Login button throws a null error"
  ↓
Sonnet: Identifies as simple, extracts error and repro
  ↓
Haiku (Explore): Locates the handler
  ↓
Haiku (general-purpose): Writes reproduction test, applies fix
  ↓
Sonnet: Confirms tests pass, reports result
```

### Difficult Bug

```
User: "Requests time out intermittently under load"
  ↓
Sonnet: Identifies as difficult, gathers context
  ↓
Haiku (Explore): Finds relevant code paths
  ↓
Opus (Plan): Root-cause analysis
  ↓
Sonnet (general-purpose): Implements fix and tests
  ↓
Sonnet: Verifies full suite passes, reports result
```

## Using the Workflow Tool

Claude Code's Workflow tool runs a script that orchestrates subagents (`agent`, `pipeline`, `parallel`, `phase`). Use it only when the user has opted in and the task has real independent parts (e.g., parallel reviewers on a large change, independent era adapters).

- **Phase order**: Implement -> Review (parallel reviewers by dimension) -> verify findings in batches -> Fix -> re-review -> Test (only after review passes)
- Use `pipeline()` by default
- Cap: no more than 4 agents per workflow unless the user asks for more
- Within the 4-agent cap, pick the model that fits each stage: haiku for search and simple work; sonnet for implement and review; opus where it makes sense (architecture, hard debugging, risky save/NBT code review)
- Never use loop-until-dry or per-finding skeptic panels unless the user asks
- Single Agent calls remain preferred for small tasks
- Note the workflow script path in `memory/session-log.md` so the run can be resumed

**Token rule**: Before launching, estimate the cost. If it would be large (many agents, big files, loops), do not run it. Use a single agent or a smaller workflow instead, or ask the user first.

## Integration with CLAUDE.md

CLAUDE.md references this workflow in Task Orchestration Workflow and Important Patterns. Sonnet reads this document before routing work.
