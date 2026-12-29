const listeners = new WeakMap();

export function attach(element, reference) {
    let source = null;
    let pointer = null;
    let destination = null;
    const handAt = event => {
        const target = document.elementFromPoint(event.clientX, event.clientY)?.closest("[data-hand]");
        return target && element.contains(target) ? Number(target.dataset.hand) : null;
    };
    const start = event => {
        if (event.button !== 0 || pointer !== null || !event.target.closest(".hand-drag")) return;
        source = Number(event.target.closest("[data-hand]").dataset.hand);
        pointer = event.pointerId;
        destination = null;
        element.setPointerCapture(event.pointerId);
        event.preventDefault();
    };
    const move = event => {
        if (event.pointerId === pointer) destination = handAt(event);
    };
    const reset = () => {
        source = null;
        pointer = null;
        destination = null;
    };
    const end = event => {
        if (event.pointerId !== pointer) return;
        const target = destination ?? handAt(event);
        if (source !== null && target !== null && source !== target) {
            void reference.invokeMethodAsync("MoveFromPointer", source, target);
        }
        reset();
    };
    const cancel = event => {
        if (event.pointerId === pointer) reset();
    };
    element.addEventListener("pointerdown", start);
    element.addEventListener("pointermove", move);
    element.addEventListener("pointerup", end);
    element.addEventListener("pointercancel", cancel);
    element.addEventListener("lostpointercapture", cancel);
    element.dataset.dragReady = "true";
    listeners.set(element, { start, move, end, cancel });
}

export function detach(element) {
    const handlers = listeners.get(element);
    if (!handlers) return;
    element.removeEventListener("pointerdown", handlers.start);
    element.removeEventListener("pointermove", handlers.move);
    element.removeEventListener("pointerup", handlers.end);
    element.removeEventListener("pointercancel", handlers.cancel);
    element.removeEventListener("lostpointercapture", handlers.cancel);
    delete element.dataset.dragReady;
    listeners.delete(element);
}
