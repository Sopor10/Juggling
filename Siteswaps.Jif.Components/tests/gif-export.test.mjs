import test from 'node:test';
import assert from 'node:assert/strict';
import { render, destroy, copyGif } from '../Jif/PassistAnimation.razor.js';

test('GIF export downloads an animated GIF when clipboard GIF is unavailable', async () => {
    let exported;
    let downloaded;
    const pixels = new Uint8ClampedArray([255, 0, 0, 255, 0, 0, 255, 255]);
    const canvas = { width: 2, height: 1 };
    const context = {
        fillRect() {}, drawImage() {},
        getImageData() { return { data: pixels }; }
    };
    const frame = {
        contentWindow: {
            passistFrame: { destroy() {} },
            requestAnimationFrame(callback) { callback(); }
        },
        contentDocument: { querySelector() { return canvas; } },
        addEventListener() {}, remove() {}
    };
    const originalDocument = globalThis.document;
    const originalCreate = URL.createObjectURL;
    const originalRevoke = URL.revokeObjectURL;
    globalThis.document = {
        createElement(tag) {
            if (tag === 'iframe') return frame;
            if (tag === 'canvas') return { getContext() { return context; } };
            return { click() { downloaded = this.download; } };
        }
    };
    URL.createObjectURL = blob => { exported = blob; return 'blob:test'; };
    URL.revokeObjectURL = () => {};
    const target = { replaceChildren() {}, appendChild() {} };
    try {
        render(target, '{}', 1);
        assert.equal(await copyGif(target), 'downloaded');
        assert.equal(downloaded, 'causal-diagram.gif');
        assert.equal(exported.type, 'image/gif');
        assert.equal((await exported.text()).slice(0, 6), 'GIF89a');
    } finally {
        destroy(target);
        globalThis.document = originalDocument;
        URL.createObjectURL = originalCreate;
        URL.revokeObjectURL = originalRevoke;
    }
});
