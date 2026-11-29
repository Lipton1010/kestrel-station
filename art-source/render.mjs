import { execFileSync } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { pathToFileURL } from 'node:url';

// Run with a private build directory containing three@0.187.0, an output directory, and Edge/Chrome.
const [scratch, output, browser] = process.argv.slice(2);
if (!browser) throw new Error('Usage: node render.mjs <scratch> <output> <chromium executable>');
const moduleURL = pathToFileURL(resolve(scratch, 'node_modules/three/build/three.module.js')).href;
const sceneURL = new URL('./scene.mjs', import.meta.url).href;
const html = resolve(scratch, 'render.html');
writeFileSync(html, `<!doctype html><body><script type="module">
import * as THREE from ${JSON.stringify(moduleURL)};
import { renderScenes } from ${JSON.stringify(sceneURL)};
try {
  await renderScenes(THREE, document.createElement('canvas'), data => {
    const result = document.createElement('img');
    result.src = data;
    document.body.append(result);
  });
} catch (e) { document.body.append(String(e.stack || e)); }
</script></body>`);
const dom = execFileSync(browser, ['--headless', '--disable-extensions', '--disable-background-networking',
  '--disable-sync', '--no-first-run', '--no-default-browser-check', '--allow-file-access-from-files',
  '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--virtual-time-budget=9000',
  '--user-data-dir=' + resolve(scratch, 'art-render-profile'), '--dump-dom', pathToFileURL(html).href],
  { encoding: 'utf8', windowsHide: true, timeout: 90000, maxBuffer: 12 * 1024 * 1024 });
const images = [...dom.matchAll(/<img src="data:image\/png;base64,([^"]+)"/g)];
if (images.length !== 7) throw new Error('Three.js rendering failed: ' + dom.slice(-900));
mkdirSync(output, {recursive: true});
for (const [index, name] of ['quiet', 'contact', 'log', 'operator', 'archive', 'shutdown', 'finale'].entries()) {
  writeFileSync(join(output, name + '.png'), Buffer.from(images[index][1], 'base64'));
}




