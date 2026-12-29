// Each frame owns one renderer. Passist rebuilds its scene on $set without
// disposing the old scene's GPU resources, so replace the frame for edits.
const widgetModule = import('https://passist.org/api/animation-widget-standalone.mjs');
let widget;
let destroyed = false;

window.passistFrame = {
    async mount(props) {
        const { default: AnimationWidget } = await widgetModule;
        if (destroyed) return;
        widget = new AnimationWidget({ target: document.getElementById('stage'), props });
    },
    destroy() {
        destroyed = true;
        const canvases = [...document.querySelectorAll('canvas')];
        try {
            widget?.$destroy();
        } finally {
            for (const canvas of canvases) {
                const gl = canvas.getContext('webgl2') || canvas.getContext('webgl');
                gl?.getExtension('WEBGL_lose_context')?.loseContext();
            }
            widget = undefined;
        }
    }
};
