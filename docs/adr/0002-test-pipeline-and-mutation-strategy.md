# Test pipeline and mutation strategy
Date: 2026-12-02
Status: Accepted

## Why

The pull request pipeline should give fast, useful feedback about production-code changes. Browser interaction and screenshot tests are valuable, but they are intended to run on `main` before deployment. The PR checks need broad unit-level coverage of production behavior so moving those browser tests off PRs does not hide regressions.

## Decision

- Use one NUnit-based test suite on Microsoft Testing Platform (MTP). Remove xUnit package references from the solution.
- On pull requests, run `dotnet test --filter "Category!=Ui&Category!=MainOnly"`. Use test categories to select checks; do not enumerate test projects in the workflow.
- On `main`, run plain `dotnet test` before deployment. This includes the UI, E2E, and design screenshot suites.
- Keep visual and layout assertions in design tests. Keep E2E tests focused on user-visible behavior and interaction semantics such as touch, keyboard, gestures, and navigation.
- Use bUnit and Verify HTML snapshots for components represented by design screenshot fixtures. Keep snapshots limited to rendered HTML. Put interaction assertions in separate tests and verify visible rendered results after interactions. Use real components and dependencies where possible; there is no database to mock.
- If a change affects fixture component markup, styles, or inputs, the agent must run and inspect the corresponding design screenshots locally. A passing HTML snapshot does not establish that the visual layout is correct.
- Run Stryker on pull requests against every production assembly reachable from the PR test suite. Mutate each production assembly once, in dependency order from inner layers outward, using the same PR test categories. Do not instrument test, design-fixture, or E2E assemblies.
- Keep a future main-pipeline failure target below 5%. A failed main-only check indicates behavior that the PR suite did not cover; the tests are treated as deterministic, not flaky.
- Run the deterministic Feeding pattern checks over 200 patterns in PRs and 2,000 patterns on `main`. Pass that mode explicitly to the test process; an NUnit test can inspect its own categories, but cannot reliably infer which command-line category filter selected it.

## Consequences

- The main workflow runs more tests than PRs and is the pre-deployment gate for UI and visual regressions.
- PR confidence comes from unit tests, component HTML snapshots and visible interaction tests, plus mutation testing of reachable production code.
- Changes to the test runner or workflow must preserve the category-based PR filter and the unfiltered main invocation.
