# Bombadil findings and fixes

1. **Blazor startup raced Bombadil's first action selection.** The app shell was
   still hydrating, so default actions had no clickable targets and exploration
   stopped. Added a state-aware `Wait` generator that remains available until
   the wizard appears.
2. **The Docker hostname was not a secure browser context.** Blazor WebAssembly
   failed because `crypto.subtle` is unavailable on arbitrary HTTP hosts. Added
   an nginx proxy container so Bombadil uses `http://localhost` while nginx
   forwards to Aspire's HTTP endpoint.
3. **Wizard history callbacks could arrive after component disposal.** Random
   Back navigation produced an unhandled `DotNetObjectReference` disposal error.
   History listeners are now disabled before component teardown, and callbacks
   already queued during teardown ignore only the known disposed-reference
   error. Applied the same protection to the Feeding page's history handler.
4. **Siteswap Lab crashed on an intermediate pattern with a fractional prop
   count.** The causal props calculator throws for these editable, not-yet-valid
   patterns. The Lab mapper now treats this expected invalid draft like other
   unsupported diagram states and omits the props summary; a regression test
   covers the case.
5. **The dual-range slider initialized after Blazor had removed it.** A longer
   exploration navigated away while `OnAfterRenderAsync` was importing the
   slider module. Its continuation passed stale element references to
   `ResizeObserver`, producing a critical renderer error. The component now
   skips initialization after disposal, and the JS initializer verifies that
   its elements are still connected before observing them.
6. **The Passist widget raced its asynchronous mount while patterns changed.**
   Random edits in the Siteswap Lab produced an unhandled `null.width` error
   inside Passist's standalone animation module. The shared wrapper destroyed
   and recreated its Svelte widget for every JIF update, which could overlap
   the widget's asynchronous mount. It now updates the mounted widget's props;
   the causal editor also waits until its diagram step is visible before
   mounting the animation.
7. **Large generation searches blocked the browser UI.** Bombadil found a
   state with 18 jugglers and period 29 where clicking Generate left the
   browser without an event for over a minute. `GenerateAsync` was collecting
   the complete result list synchronously before yielding it. It now walks the
   search tree asynchronously and yields to the browser every 256 visited
   nodes, so cancellation and rendering can run during expensive searches. A
   regression test verifies that a no-result search yields to cancellation.
8. **Radio groups exposed no selected value to assistive technology.** The
   property checker found a visible radio group with no `aria-checked="true"`
   option. Several components passed C# booleans directly to `aria-checked`;
    those now render the required lowercase `true`/`false` values.
9. **Other ARIA boolean states were empty or malformed.** A generic property
   for `aria-expanded` and `aria-pressed` found the same direct-boolean binding
   issue on the navigation menu, editor preset controls, detail controls, and
   Feeding's display toggle. These now render explicit lowercase string values;
   the property checks all visible expanded/pressed states.
10. **Siteswap Lab did expensive hidden work and repeated diagram mapping.**
    The inactive Throws step constructed a pattern table, JIF, and embedded
    editor while the user was still changing the setup. Repeated renders also
    rebuilt derived editor data, and causal-arrow mapping scanned all throws
    for every arrow. The hidden step is now mounted only when active, derived
    data is cached and invalidated on relevant edits, and causal mapping uses
    indexed candidates. Regression tests cover the mapping and E2E covers
    Passist rendering. This materially improved normal edit responsiveness.
11. **High-activity mobile exploration can still stall the Bombadil driver.** A
    360×800 run entered the Lab's Throws step after rapid edits, then Bombadil
    logged a `Runtime.evaluate` timeout and stopped after 60 seconds without a
    driver event. A subsequent 90-second mobile run reached its time limit
    without reproducing the stall. Neither trace has an uncaught exception or
    console error; the three-minute desktop run also reached its time limit
    without violations. This remains an intermittent driver/app responsiveness
    issue, not a reproduced application exception.
12. **Generation could render after the wizard had been removed.** The page
    disposed its JS history/swipe handlers before cancelling its asynchronous
    search. A search continuation could therefore attempt to render while its
    renderer was being torn down. Disposal now marks the page inactive and
    cancels generation first; streamed result updates and focus/render work
    stop once teardown starts. An E2E regression starts a large search, waits
    for its spinner, navigates to Siteswap Lab, and confirms no renderer error.
13. **A heavily restored Siteswap Lab state delayed UI readiness.** One broad
    three-minute run reached a restored Lab URL whose trace reported 7,116 DOM
    nodes. After a reload/back sequence, Bombadil observed no visible text,
    headings, or controls for over 10 seconds and failed the generic readiness
    property. Per-cell CSS and accessible-name generation was repeatedly
    rebuilding the full collision/empty landing sets and scanning all throws
    for selected-cell sources. Those summaries are now cached for each model
    state, and causal diagram construction is deferred until that view opens.
    A direct 8-person × 64-beat deep link now renders quickly enough for
    Bombadil to begin editing within its first few seconds; a 45-second run
    found no property violation. The route-focused spec also opens generic
    `aria-expanded="false"` buttons and checks expanded controls' `aria-controls`
    targets remain visible. A formal E2E deep-link regression is still absent.
An initial numeric-range property also flagged values while a number field was
being edited. The app clamps the setting when saved, so that property was
replaced with checks that visible controls declare coherent constraints. The
initial app hydration period is treated as an expected state; the wait
generator remains available until visible page content is rendered.

One later run observed a critical Blazor renderer console entry during a rapid
generate / history navigation sequence. Bombadil's default console capture did
not include the exception argument, and the same sequence did not recur in the
next three-minute exploration. The specification now records the additional
`console.error` arguments in trace snapshots to make a recurrence actionable.

Rebuilding the WebAssembly project while Aspire remained running once left its
static asset manifest stale, so the browser requested an old PDB name and the
test connection closed. Restarting Aspire after the build refreshed the served
manifest; the same high-state test then ran without asset-fetch or console
errors.
