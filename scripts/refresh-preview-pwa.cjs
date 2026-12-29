// A reused publish has its base URL changed for each preview. Update the
// manifest and the HTML copy to match the changed index.
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');

const root = path.resolve(process.argv[2]);
const manifestPath = path.join(root, 'service-worker-assets.js');
const manifestText = fs.readFileSync(manifestPath, 'utf8').replace(/^\uFEFF/, '');
const manifest = JSON.parse(manifestText.slice(manifestText.indexOf('{'), manifestText.lastIndexOf('}') + 1));
const hash = bytes => crypto.createHash('sha256').update(bytes).digest('base64');
const index = fs.readFileSync(path.join(root, 'index.html'));
const asset = manifest.assets.find(item => item.url === 'index.html');
if (!asset) throw new Error('Missing index.html in PWA manifest');
asset.hash = 'sha256-' + hash(index);
fs.writeFileSync(path.join(root, 'index.html.dat'), index);
// Changing the base URL must also change the worker's cache version.
manifest.version = hash(JSON.stringify(manifest.assets)).slice(0, 12);
fs.writeFileSync(manifestPath, 'self.assetsManifest = ' + JSON.stringify(manifest, null, 2) + ';');
const workerPath = path.join(root, 'service-worker.js');
const worker = fs.readFileSync(workerPath, 'utf8');
fs.writeFileSync(workerPath, worker.replace(/^\/\* Manifest version:.*?\*\//,
    '/* Manifest version: ' + manifest.version + ' */'));
