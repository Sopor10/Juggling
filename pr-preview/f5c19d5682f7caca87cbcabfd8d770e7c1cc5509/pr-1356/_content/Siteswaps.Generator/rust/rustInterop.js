let worker;
const pending = new Map();

function ensureWorker() {
    if (worker) return worker;

    worker = new Worker(new URL("./rustWorker.js", import.meta.url), { type: "module" });
    worker.onmessage = ({ data }) => {
        const request = pending.get(data.requestId);
        if (!request) return;
        pending.delete(data.requestId);
        if (data.error) request.reject(new Error(data.error));
        else request.resolve(data.rows);
    };
    worker.onerror = (event) => {
        const failedWorker = worker;
        worker = undefined;
        failedWorker?.terminate();
        for (const request of pending.values()) request.reject(new Error(event.message || "Rust generator worker failed."));
        pending.clear();
    };
    return worker;
}

export function generate(requestJson, requestId) {
    return new Promise((resolve, reject) => {
        pending.set(requestId, { resolve, reject });
        try {
            ensureWorker().postMessage({ requestJson, requestId });
        } catch (error) {
            pending.delete(requestId);
            reject(error);
        }
    });
}

export function cancel(requestId) {
    const request = pending.get(requestId);
    if (!request) return;
    pending.delete(requestId);
    const activeWorker = worker;
    worker = undefined;
    activeWorker?.terminate();
    request.reject(new DOMException("Generation cancelled.", "AbortError"));
    for (const other of pending.values()) other.reject(new DOMException("Generation cancelled.", "AbortError"));
    pending.clear();
}
