// Starts a Helio app on WebAssembly: the page only needs <script type="module" src="_content/Helio.Wasm/helio-wasm.js"></script>.
// Files the app reads with File (stylesheets, Localization strings, data) are listed in the tag's data-files, space separated,
// paths relative to the page: they are downloaded into WebAssembly's file system, at the same path under "/", before Main runs.
// The app's windows run in .NET on this thread; helio.js paints their frames and turns input into messages for them.
import { dotnet } from '../../_framework/dotnet.js';
import { createClient, showStatus } from './helio.js';

document.head.insertAdjacentHTML('beforeend',
  '<style>html,body{margin:0;height:100%;overflow:hidden}canvas{display:block;outline:none;touch-action:none}</style>');
const cv = document.createElement('canvas');
cv.tabIndex = 0;
document.body.append(cv);

let host, scheduled = false, previous = performance.now();
// a frame only after input, a load or a change, and every display frame while something moves: an idle app costs nothing
function schedule() {
  if (scheduled || !host) return;
  scheduled = true;
  requestAnimationFrame(now => {
    scheduled = false;
    const busy = host.Tick(Math.max(0, now - previous) / 1000);
    previous = now;
    if (busy) schedule();
  });
}

const fontUrls = [new URL('helio.ttf', import.meta.url).href];
// shortcut: Assets.BaseDirectory is "/" in WebAssembly, so the app's file paths become page-relative URLs; serving the app below a subfolder works, other base folders don't
const url = path => path.replace(/^\/+/, '');
const client = createClient(cv, {
  send: m => { host?.Input(JSON.stringify(m)); schedule(); },
  imageUrl: url,
  fontUrl: id => fontUrls[id],
  loaded: () => { host?.Loaded(); schedule(); },
});

const g = document.createElement('canvas').getContext('2d');
const runtime = await dotnet.create();
runtime.setModuleImports('helio', {
  frame: json => client.frame(JSON.parse(json)),
  schedule,
  copy: text => client.copy(text),
  end: () => showStatus('end'),
  measure: (font, size, text) => { g.font = `${size}px ${client.font(font)}`; return g.measureText(text).width; },
  lineMetrics: (font, size) => {
    g.font = `${size}px ${client.font(font)}`;
    const m = g.measureText('Hg');
    return [m.fontBoundingBoxAscent, m.fontBoundingBoxDescent];
  },
  imageSize: path => { const img = client.image(path); return img.complete && img.naturalWidth ? [img.naturalWidth, img.naturalHeight] : []; },
  addFont: path => fontUrls.push(url(path)) - 1,
});

// shortcut: files are copied in at startup and never written back, so what the app saves is lost on reload
const files = document.querySelector('script[src$="helio-wasm.js"]')?.dataset.files?.split(/\s+/).filter(Boolean) ?? [];
await Promise.all(files.map(async file => {
  const response = await fetch(file);
  if (!response.ok) return console.error(`Helio: couldn't load ${file} (${response.status})`);
  const path = '/' + url(file), slash = path.lastIndexOf('/');
  runtime.Module.FS_createPath('/', path.slice(1, slash), true, true);
  runtime.Module.FS_createDataFile(path.slice(0, slash) || '/', path.slice(slash + 1), new Uint8Array(await response.arrayBuffer()), true, true, true);
}));

// the bundled font first, so the first layout measures with it
client.font(0);
await document.fonts.load('14px helio0');
host = (await runtime.getAssemblyExports('Helio.Wasm')).Helio.Wasm.WasmHost;
await runtime.runMain();
client.resize();
schedule();
// like the desktop loop's 500 ms wait: async app code that calls Invalidate() gets painted without waiting for input
setInterval(schedule, 500);
