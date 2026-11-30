import init, { generate_request_json } from "./siteswaps_generator.js";

let initialized;

self.onmessage = async ({ data }) => {
    try {
        initialized ??= init();
        await initialized;
        const rows = JSON.parse(generate_request_json(data.requestJson));
        self.postMessage({ requestId: data.requestId, rows });
    } catch (error) {
        self.postMessage({ requestId: data.requestId, error: String(error) });
    }
};
