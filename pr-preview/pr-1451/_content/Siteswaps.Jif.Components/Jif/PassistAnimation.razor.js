const widgets = new WeakMap();
const updateDelay = 200;

function removeFrame(state) {
    const frame = state.frame;
    if (!frame) return;
    state.frame = undefined;
    // Release the WebGL context while its canvas is still reachable.
    frame.contentWindow?.passistFrame?.destroy();
    frame.remove();
}

function mountFrame(target, state) {
    removeFrame(state);
    const frame = document.createElement('iframe');
    frame.title = 'Passist-JIF-Animation';
    frame.className = 'passist-animation-frame';
    frame.src = new URL('./PassistFrame.html', import.meta.url).href;
    state.frame = frame;
    frame.addEventListener('load', async () => {
        if (state.frame !== frame) return;
        try {
            await frame.contentWindow.passistFrame.mount(state.props);
        } catch (error) {
            if (state.frame === frame) {
                frame.contentDocument.body.textContent = 'Passist-Widget konnte nicht geladen werden: ' + error.message;
            }
        }
    }, { once: true });
    target.appendChild(frame);
}

export function render(target, jifJson, animationSpeed, teaser = false, enableSettings = true) {
    const props = { jif: JSON.parse(jifJson), animationSpeed, teaser, enableSettings };
    let state = widgets.get(target);
    if (!state) {
        state = { props };
        widgets.set(target, state);
        target.replaceChildren();
        mountFrame(target, state);
        return;
    }

    state.props = props;
    scheduleFrame(target, state);
}

function scheduleFrame(target, state) {
    clearTimeout(state.timer);
    // Edits can arrive on every pointer move. Render once after the edits settle.
    state.timer = setTimeout(() => mountFrame(target, state), updateDelay);
}

export function update(target, animationSpeed) {
    const state = widgets.get(target);
    if (!state) return;
    state.props = { ...state.props, animationSpeed };
    scheduleFrame(target, state);
}

export function destroy(target) {
    const state = widgets.get(target);
    if (!state) return;
    clearTimeout(state.timer);
    widgets.delete(target);
    removeFrame(state);
}
