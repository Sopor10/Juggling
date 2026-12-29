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

// Capture the rendered animation in its own frame while the WebGL buffer is live.
async function createGif(target) {
    const frame = widgets.get(target)?.frame;
    const frameWindow = frame?.contentWindow;
    const canvas = frame?.contentDocument?.querySelector('canvas');
    if (!frameWindow || !canvas || !canvas.width || !canvas.height)
        throw new Error('Animation unavailable');

    const encoderUrl = new URL(
        import.meta.url.startsWith('file:') ? '../wwwroot/Jif/gifenc.esm.js' : './gifenc.esm.js',
        import.meta.url);
    const { GIFEncoder, quantize, applyPalette } = await import(encoderUrl.href);
    const output = document.createElement('canvas');
    const scale = Math.min(1, 480 / canvas.width, 360 / canvas.height);
    output.width = Math.max(1, Math.round(canvas.width * scale));
    output.height = Math.max(1, Math.round(canvas.height * scale));
    const context = output.getContext('2d', { willReadFrequently: true });
    const encoder = GIFEncoder();
    for (let index = 0; index < 24; index++) {
        await new Promise(resolve => {
            const next = () => frameWindow.requestAnimationFrame(resolve);
            if (index === 0) next();
            else setTimeout(next, 80);
        });
        if (widgets.get(target)?.frame !== frame) throw new Error('Animation changed');
        context.fillStyle = '#ffffff';
        context.fillRect(0, 0, output.width, output.height);
        context.drawImage(canvas, 0, 0, output.width, output.height);
        const pixels = context.getImageData(0, 0, output.width, output.height).data;
        const palette = quantize(pixels, 256);
        encoder.writeFrame(applyPalette(pixels, palette), output.width, output.height, { palette, delay: 100 });
    }
    encoder.finish();
    return new Blob([encoder.bytes()], { type: 'image/gif' });
}

export async function copyGif(target) {
    // Start clipboard access during the user gesture where supported.
    const gif = createGif(target);
    if (globalThis.ClipboardItem && navigator.clipboard?.write && ClipboardItem.supports?.('image/gif')) {
        try {
            await navigator.clipboard.write([new ClipboardItem({ 'image/gif': gif })]);
            return 'copied';
        } catch {
            // Some browsers advertise GIF support but deny clipboard writes.
        }
    }
    const blob = await gif;
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = 'causal-diagram.gif';
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
    return 'downloaded';
}
