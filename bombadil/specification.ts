export * from "@antithesishq/bombadil/browser/defaults";

import { actions, always, eventually, extract, now } from "@antithesishq/bombadil";
import { getFingerprint } from "@antithesishq/bombadil/browser";

const formatConsoleArgument = (argument: unknown): string => {
  if (typeof argument === "string") return argument;
  try {
    const serialized = JSON.stringify(argument);
    return serialized ?? Object.prototype.toString.call(argument);
  } catch {
    return Object.prototype.toString.call(argument);
  }
};

// Keep this observation based on common browser semantics so it remains useful
// as pages and component implementations evolve.
const page = extract(({ document }) => {
  const body = document.body;
  if (!body) return null;

  // The default console property preserves only each entry's first message.
  // Keep the remaining arguments too: Blazor sends the exception as an extra
  // console argument, which is essential when a renderer error is found.
  const view = document.defaultView as (Window & {
    __bombadilConsoleDetails?: string[][];
    __bombadilConsoleWrapped?: boolean;
  }) | null;
  if (view && !view.__bombadilConsoleWrapped) {
    const originalError = view.console.error.bind(view.console);
    view.__bombadilConsoleDetails = [];
    view.console.error = (...args: unknown[]) => {
      const details = args.map((argument) => {
        if (typeof argument === "string") return argument;
        return formatConsoleArgument(argument);
      });
      view.__bombadilConsoleDetails?.push(details);
      // Persist diagnostics on the document too, so state snapshots retain
      // exception arguments even if the browser runner only stores the first
      // console message in its own console property.
      const root = view.document.documentElement;
      if (root) root.dataset.bombadilConsoleDetails = JSON.stringify(view.__bombadilConsoleDetails);
      originalError(...args);
    };
    view.__bombadilConsoleWrapped = true;
  }

  const visible = (element: Element) => {
    if (!element.isConnected) return false;
    const style = getComputedStyle(element);
    return (
      style.display !== "none" &&
      style.visibility !== "hidden" &&
      element.getClientRects().length > 0
    );
  };

  const visibleRoles = (selector: string) =>
    Array.from(body.querySelectorAll(selector)).filter(visible);

  const tabLists = visibleRoles('[role="tablist"]');
  const invalidTabListCount = tabLists.filter((tabList) => {
    const tabCount = Array.from(tabList.querySelectorAll('[role="tab"]')).filter(visible).length;
    const selectedCount = Array.from(
      tabList.querySelectorAll('[role="tab"][aria-selected="true"]'),
    ).filter(visible).length;
    return tabCount > 0 && selectedCount !== 1;
  }).length;
  const radioGroups = visibleRoles('[role="radiogroup"]');
  const invalidRadioGroups = radioGroups.flatMap((group) => {
    const radios = Array.from(group.querySelectorAll('[role="radio"]')).filter(visible);
    const checkedCount = radios.filter((radio) => radio.getAttribute("aria-checked") === "true").length;
    return radios.length > 0 && checkedCount !== 1
      ? [{ label: group.getAttribute("aria-label"), checkedCount, radioCount: radios.length }]
      : [];
  });
  const expandedStateIssues = visibleRoles("[aria-expanded]").flatMap((element) => {
    const expanded = element.getAttribute("aria-expanded");
    const controls = element.getAttribute("aria-controls")?.split(/\s+/).filter(Boolean) ?? [];
    const controlledTargets = controls.map((id) => body.ownerDocument.getElementById(id));
    const invalidValue = expanded !== "true" && expanded !== "false";
    const missingExpandedTarget = expanded === "true" && controls.length > 0 &&
      controlledTargets.some((target) => target === null || !visible(target));
    return invalidValue || missingExpandedTarget
      ? [{ tag: element.tagName.toLowerCase(), expanded, controls, missingExpandedTarget,
          label: element.getAttribute("aria-label") ?? element.textContent?.trim().slice(0, 60) }]
      : [];
  });
  const invalidPressedStates = visibleRoles("[aria-pressed]").flatMap((element) => {
    const pressed = element.getAttribute("aria-pressed");
    return pressed !== "true" && pressed !== "false" && pressed !== "mixed"
      ? [{ tag: element.tagName.toLowerCase(), pressed,
          label: element.getAttribute("aria-label") ?? element.textContent?.trim().slice(0, 60) }]
      : [];
  });

  const ids = Array.from(body.querySelectorAll("[id]"))
    .map((element) => element.id)
    .filter((id) => id.length > 0);
  const idCounts = new Map<string, number>();
  for (const id of ids) idCounts.set(id, (idCounts.get(id) ?? 0) + 1);
  const duplicateIds = Array.from(idCounts, ([id, count]) => ({ id, count }))
    .filter(({ count }) => count > 1);
  const brokenIdReferences = visibleRoles(
    "[aria-labelledby], [aria-describedby], [aria-controls]",
  ).flatMap((element) => {
    const attributes = ["aria-labelledby", "aria-describedby", "aria-controls"];
    const missing = attributes.flatMap((attribute) =>
      (element.getAttribute(attribute)?.split(/\s+/).filter(Boolean) ?? [])
        .filter((id) => !body.ownerDocument.getElementById(id))
        .map((id) => ({ attribute, id })),
    );
    return missing.length > 0
      ? [{ tag: element.tagName.toLowerCase(), missing,
          label: element.getAttribute("aria-label") ?? element.textContent?.trim().slice(0, 60) }]
      : [];
  });

  const controls = visibleRoles(
    'button, input, select, textarea, a[href], [role="button"], [role="radio"], [role="checkbox"], [role="switch"]',
  );
  const unnamedControlCount = controls.filter((element) => {
    if (element.getAttribute("aria-hidden") === "true") return false;
    if (element instanceof HTMLInputElement && ["hidden", "submit", "reset", "image"].includes(element.type)) return false;
    const inputLabel =
      element instanceof HTMLInputElement ||
      element instanceof HTMLSelectElement ||
      element instanceof HTMLTextAreaElement
        ? element.labels?.length
        : 0;
    const hasName =
      Boolean(element.getAttribute("aria-label")?.trim()) ||
      Boolean(element.getAttribute("aria-labelledby")) ||
      Boolean(element.getAttribute("title")?.trim()) ||
      Boolean(element.getAttribute("alt")?.trim()) ||
      Boolean(inputLabel) ||
      Boolean(element.textContent?.trim());
    return !hasName;
  }).length;

  const invalidNumericBounds = visibleRoles('input[type="number"]').filter((element) => {
    const input = element as HTMLInputElement;
    const min = input.min === "" ? Number.NEGATIVE_INFINITY : Number(input.min);
    const max = input.max === "" ? Number.POSITIVE_INFINITY : Number(input.max);
    return Number.isNaN(min) || Number.isNaN(max) || min > max;
  }).length;

  const invalidRangeValues = visibleRoles('input[type="range"]').filter((element) => {
    const input = element as HTMLInputElement;
    return !input.validity.valid;
  }).length;

  const visibleHeadingCount = visibleRoles("h1, h2, h3, h4, h5, h6").length;
  const disclosureToggle = visibleRoles('button[aria-expanded="false"]')
    .map((element) => {
      const rect = element.getBoundingClientRect();
      return rect.width > 0 && rect.height > 0
        ? {
            fingerprint: getFingerprint(element),
            point: { x: rect.left + rect.width / 2, y: rect.top + rect.height / 2 },
          }
        : null;
    })
    .find((target) => target !== null) ?? null;
  const interactiveCount = controls.length;
  const bodyTextLength = body.innerText.trim().length;
  // Error documents can have a title and heading but are not an application
  // state. Leave them to Bombadil's HTTP status property instead of treating
  // them as a fully rendered UI.
  const hasRenderedContent = bodyTextLength > 0 && interactiveCount > 0;

  return {
    ready: hasRenderedContent,
    disclosureToggle,
    visibleInteractiveCount: interactiveCount,
    visibleHeadingCount,
    invalidTabListCount,
    invalidRadioGroups,
    expandedStateIssues,
    invalidPressedStates,
    duplicateIds,
    brokenIdReferences,
    unnamedControlCount,
    invalidNumericBounds,
    invalidRangeValues,
    pageTitle: document.title,
    consoleDetails: view?.__bombadilConsoleDetails ?? [],
    persistedConsoleDetails: body.ownerDocument.documentElement.dataset.bombadilConsoleDetails ?? "[]",
    bodyTextLength: body.innerText.trim().length,
    activeElementIsConnected:
      document.activeElement === null || document.activeElement === document.body || document.activeElement.isConnected,
    focusTargetIsVisible:
      document.activeElement === null ||
      document.activeElement === document.body ||
      !document.activeElement.matches("[aria-hidden='true']") &&
        document.activeElement.closest("[aria-hidden='true']") === null,
  };
});

export const waitForApplicationToRender = actions(() =>
  page.current === null || !page.current.ready ? ["Wait"] : [],
);

// Exercise native disclosure buttons generically. The document semantics make
// this reusable across components without coupling to product-specific CSS.
export const expandVisibleDisclosures = actions(() =>
  page.current?.disclosureToggle ? [{ Click: page.current.disclosureToggle }] : [],
);

export const renderedContentEventuallyAppears = always(
  now(() => page.current !== null && !page.current.ready).implies(
    eventually(() => page.current?.ready === true).within(10, "seconds"),
  ),
);

export const renderedPageHasContent = always(
  () => page.current === null || !page.current.ready || page.current.pageTitle.length > 0,
);

export const renderedPageOffersInteraction = always(
  () => page.current === null || !page.current.ready || page.current.visibleInteractiveCount > 0,
);

export const visibleTabListsHaveOneSelectedTab = always(
  () => page.current === null || page.current.invalidTabListCount === 0,
);

export const visibleRadioGroupsHaveOneCheckedOption = always(
  () => page.current === null || page.current.invalidRadioGroups.length === 0,
);

export const interactiveAriaStatesUseValidValues = always(
  () => page.current === null ||
    page.current.expandedStateIssues.length === 0 && page.current.invalidPressedStates.length === 0,
);

export const visibleFormControlsHaveCoherentConstraints = always(
  () => page.current === null || page.current.invalidNumericBounds === 0 && page.current.invalidRangeValues === 0,
);

export const visibleControlsHaveAccessibleNames = always(
  () => page.current === null ||
    page.current.unnamedControlCount === 0 && page.current.brokenIdReferences.length === 0,
);

export const documentIdsAreUnique = always(
  () => page.current === null || page.current.duplicateIds.length === 0,
);

export const consoleErrorsDoNotCarryUnhandledDetails = always(
  () => page.current === null || page.current.consoleDetails.length === 0,
);

export const focusRemainsWithinTheRenderedDocument = always(
  () => page.current === null || page.current.activeElementIsConnected && page.current.focusTargetIsVisible,
);
