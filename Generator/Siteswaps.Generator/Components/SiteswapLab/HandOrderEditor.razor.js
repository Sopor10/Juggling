const listeners = new WeakMap();

export function attach(element, reference) {
    let source = null;
    const start = event => {
        if (event.button !== 0 || !event.target.closest(".hand-drag")) return;
        source = Number(event.target.closest("[data-hand]").dataset.hand);
        element.setPointerCapture(event.pointerId);
        event.preventDefault();
    };
    const end = event => {
        if (source === null) return;
        const target = document.elementFromPoint(event.clientX, event.clientY)?.closest("[data-hand]");
        if (target && element.contains(target)) {
            void reference.invokeMethodAsync("MoveFromPointer", source, Number(target.dataset.hand));
        }
        source = null;
    };
    const cancel = () => { source = null; };
    element.addEventListener("pointerdown", start);
    element.addEventListener("pointerup", end);
    element.addEventListener("pointercancel", cancel);
    element.dataset.dragReady = "true";
    listeners.set(element, { start, end, cancel });
}

export function detach(element) {
    const handlers = listeners.get(element);
    if (!handlers) return;
    element.removeEventListener("pointerdown", handlers.start);
    element.removeEventListener("pointerup", handlers.end);
    element.removeEventListener("pointercancel", handlers.cancel);
    delete element.dataset.dragReady;
    listeners.delete(element);
}
