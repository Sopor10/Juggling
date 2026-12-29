let activeDrag;

function svgPoint(svg, clientX, clientY) {
    const point = svg.createSVGPoint();
    point.x = clientX;
    point.y = clientY;
    const matrix = svg.getScreenCTM();
    if (!matrix) return null;
    return point.matrixTransform(matrix.inverse());
}

function begin(svg, dotnet, pointerId, method, values) {
    stop();
    let pending;
    let inFlight = Promise.resolve();
    let frame;
    let busy = false;
    let ending = false;

    function send() {
        frame = undefined;
        if (!pending || ending || busy) return;
        const args = pending;
        pending = undefined;
        busy = true;
        // Keep at most one interop call in flight during a drag.
        inFlight = dotnet.invokeMethodAsync(method, ...args).catch(() => {}).finally(() => {
            busy = false;
            if (pending && !ending && frame === undefined) frame = requestAnimationFrame(send);
        });
    }

    const move = event => {
        if (event.pointerId !== pointerId) return;
        const point = svgPoint(svg, event.clientX, event.clientY);
        if (!point) return;
        pending = values(point);
        if (!busy && frame === undefined) frame = requestAnimationFrame(send);
        event.preventDefault();
    };
    const cleanup = () => {
        ending = true;
        if (frame !== undefined) cancelAnimationFrame(frame);
        document.removeEventListener("pointermove", move);
        document.removeEventListener("pointerup", finish, true);
        document.removeEventListener("pointercancel", finish);
        activeDrag = undefined;
    };
    const finish = async event => {
        if (event.pointerId !== pointerId) return;
        cleanup();
        await inFlight;
        if (pending) await dotnet.invokeMethodAsync(method, ...pending).catch(() => {});
        await dotnet.invokeMethodAsync("FinishDrag").catch(() => {});
    };
    activeDrag = cleanup;
    document.addEventListener("pointermove", move, { passive: false });
    document.addEventListener("pointerup", finish, true);
    document.addEventListener("pointercancel", finish);
}

export function startMove(svg, dotnet, person, pointerId) {
    begin(svg, dotnet, pointerId, "MovePerson",
        point => [person, (point.x - 180) / 145, (point.y - 120) / 85]);
}

export function startRotate(svg, dotnet, person, pointerId, centerX, centerY) {
    begin(svg, dotnet, pointerId, "RotatePersonTo", point => {
        const degrees = Math.atan2(point.x - centerX, centerY - point.y) * 180 / Math.PI;
        return [person, (degrees + 360) % 360];
    });
}

export function stop() {
    activeDrag?.();
}

export function showDialog(dialog) {
    if (!dialog.open) dialog.showModal();
}

export function closeDialog(dialog) {
    if (dialog.open) dialog.close();
}
