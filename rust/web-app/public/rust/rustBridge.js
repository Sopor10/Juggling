import { cancel, generate } from "../../../../public/rust/rustInterop.js";
const batches = new Map();

export async function generateJson(requestsJson, requestId) {
    const requests = JSON.parse(requestsJson);
    const childIds = requests.map((_, index) => `${requestId}:${index}`);
    batches.set(requestId, childIds);
    try {
        return await Promise.all(requests.map((request, index) =>
            generate(JSON.stringify(request), childIds[index])
        ));
    } finally {
        batches.delete(requestId);
    }
}

export function cancelJson(requestId) {
    for (const childId of batches.get(requestId) || []) cancel(childId);
    batches.delete(requestId);
}
