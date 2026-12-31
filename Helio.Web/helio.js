// Helio's browser client, shared by Helio.Web (over a WebSocket) and Helio.Wasm (in the page): paints a frame's drawing
// commands in the canvas and turns the user's input into messages. Where messages go is the caller's: send(message).
//   imageUrl(path), fontUrl(id): where the browser loads them from
//   loaded(): an image or font arrived; by default the last frame is painted again
export function createClient(cv, { send, imageUrl, fontUrl, loaded }) {
  const g = cv.getContext('2d');
  const colors = new Map(), images = new Map(), fonts = new Map();
  let last = null, depth = 0, skipPop = false;
  loaded ??= () => last && draw(last);

  function color(c) {
    let s = colors.get(c);
    if (!s) colors.set(c, s = `rgba(${(c >> 16) & 255},${(c >> 8) & 255},${c & 255},${((c >>> 24) / 255).toFixed(3)})`);
    return s;
  }

  function image(path) {
    let img = images.get(path);
    if (!img) {
      img = new Image();
      img.onload = loaded;
      img.src = imageUrl(path);
      images.set(path, img);
    }
    return img;
  }

  // text drawn before its font loads is drawn again when it arrives
  function font(id) {
    let name = fonts.get(id);
    if (!name) {
      fonts.set(id, name = 'helio' + id);
      new FontFace(name, `url(${fontUrl(id)})`).load().then(f => { document.fonts.add(f); loaded(); });
    }
    return name;
  }

  function draw(frame) {
    const dpr = devicePixelRatio || 1;
    g.reset();
    g.setTransform(dpr, 0, 0, dpr, 0, 0);
    g.textBaseline = 'alphabetic';
    let x = 0, y = 0, family = font(0);
    for (const c of frame.d) {
      switch (c[0]) {
        case 'o': x = c[1]; y = c[2]; break;
        case 'f': g.fillStyle = color(c[5]); g.fillRect(x + c[1], y + c[2], c[3], c[4]); break;
        // SDL outlines the pixels inside the rectangle; half-pixel offsets keep canvas lines crisp
        case 'r': g.strokeStyle = color(c[5]); g.lineWidth = 1; g.strokeRect(x + c[1] + .5, y + c[2] + .5, c[3] - 1, c[4] - 1); break;
        case 'l': g.strokeStyle = color(c[5]); g.lineWidth = 1; g.beginPath(); g.moveTo(x + c[1] + .5, y + c[2] + .5); g.lineTo(x + c[3] + .5, y + c[4] + .5); g.stroke(); break;
        case 'F': family = font(c[1]); break;
        case 't': g.fillStyle = color(c[4]); g.font = c[5] + 'px ' + family; g.fillText(c[1], x + c[2], y + c[3]); break;
        case 'c': g.save(); g.beginPath(); g.rect(x + c[1], y + c[2], c[3], c[4]); g.clip(); break;
        case 'p': g.restore(); break;
        case 'i': { const img = image(c[1]); if (img.complete && img.naturalWidth) g.drawImage(img, x + c[2], y + c[3], c[4], c[5]); break; }
      }
    }
    // a refused close or a popup closed by Back leaves more windows than entries: push them again
    while (depth < frame.n - 1) { history.pushState(null, ''); depth++; }
    // windows the app closed itself: drop their entries, ignoring the popstate that causes
    if (depth > frame.n - 1) { skipPop = true; history.go(frame.n - 1 - depth); depth = frame.n - 1; }
    cv.style.cursor = frame.cursor;
    document.title = frame.title;
  }

  function resize() {
    const dpr = devicePixelRatio || 1;
    cv.width = Math.round(innerWidth * dpr);
    cv.height = Math.round(innerHeight * dpr);
    cv.style.width = innerWidth + 'px';
    cv.style.height = innerHeight + 'px';
    if (last) draw(last);
    send(['r', innerWidth, innerHeight, matchMedia('(prefers-color-scheme: dark)').matches]);
  }

  addEventListener('resize', resize);
  matchMedia('(prefers-color-scheme: dark)').addEventListener('change', resize);
  addEventListener('popstate', () => {
    if (skipPop) { skipPop = false; return; }
    depth--;
    send(['back']);
  });

  // Helio's KeyModifiers: Shift 1, Control 2 (Command on macOS), Alt 4
  const mods = e => (e.shiftKey ? 1 : 0) | (e.ctrlKey || e.metaKey ? 2 : 0) | (e.altKey ? 4 : 0);
  const point = e => [e.offsetX, e.offsetY];
  let finger = null;

  cv.addEventListener('pointerdown', e => {
    cv.focus();
    cv.setPointerCapture(e.pointerId);
    if (e.pointerType === 'touch') {
      if (finger !== null) return;
      finger = e.pointerId;
      send(['td', ...point(e)]);
    } else send(['d', ...point(e), e.button, mods(e)]);
    e.preventDefault();
  });
  cv.addEventListener('pointermove', e => {
    if (e.pointerType !== 'touch') send(['m', ...point(e)]);
    else if (e.pointerId === finger) send(['tm', ...point(e)]);
  });
  cv.addEventListener('pointerup', e => {
    if (e.pointerType !== 'touch') send(['u', ...point(e), e.button]);
    else if (e.pointerId === finger) { finger = null; send(['tu', ...point(e)]); }
  });
  cv.addEventListener('contextmenu', e => e.preventDefault());
  cv.addEventListener('wheel', e => {
    // Helio counts notches, up positive; Chrome sends 100 px per notch, Firefox 3 lines
    const unit = e.deltaMode === 1 ? 3 : e.deltaMode === 2 ? 1 : 100;
    send(['w', -e.deltaX / unit, -e.deltaY / unit]);
    e.preventDefault();
  }, { passive: false });

  const named = {
    Backspace: 'Backspace', Delete: 'Delete', ArrowLeft: 'Left', ArrowRight: 'Right', ArrowUp: 'Up', ArrowDown: 'Down',
    Home: 'Home', End: 'End', Enter: 'Enter', Tab: 'Tab', Escape: 'Escape', PageUp: 'PageUp', PageDown: 'PageDown', ' ': 'Space'
  };

  cv.addEventListener('keydown', e => {
    const m = mods(e);
    // Ctrl+V is left to the browser: its paste event is the only way to read the clipboard
    if ((m & 6) === 2 && e.code === 'KeyV') return;
    let key = named[e.key];
    if (!key && /^Key[A-Z]$/.test(e.code)) key = e.code[3];
    if (!key && /^F([1-9]|1[0-2])$/.test(e.key)) key = e.key;
    if (key) send(['k', key, m]);
    // typed characters, AltGr (Ctrl+Alt) ones included; dead keys arrive as the composed character on the next key
    if ([...e.key].length === 1 && !e.isComposing && ((m & 2) === 0 || (m & 6) === 6)) send(['t', e.key]);
    if (key !== 'F12') e.preventDefault();
  });
  document.addEventListener('paste', e => {
    send(['p', e.clipboardData.getData('text')]);
    e.preventDefault();
  });

  return {
    frame(m) { last = m; draw(m); },
    resize,
    image,
    font,
    copy(text) { navigator.clipboard?.writeText(text).catch(() => {}); },
  };
}

// shortcut: English and Spanish only, a text table when apps need other languages
const es = navigator.language.startsWith('es');

// The app ended or the connection dropped: a banner over everything; tapping it reloads
export function showStatus(kind) {
  const text = kind === 'end'
    ? (es ? 'La aplicación se ha cerrado. Toca para abrirla de nuevo.' : 'The app has closed. Tap to open it again.')
    : (es ? 'Desconectado del servidor. Toca para reconectar.' : 'Disconnected from the server. Tap to reconnect.');
  let banner = document.getElementById('helio-status');
  if (banner) return;
  banner = document.createElement('div');
  banner.id = 'helio-status';
  banner.style.cssText = 'position:fixed;inset:0;display:grid;place-items:center;font:18px sans-serif;color:#fff;background:#0008;cursor:pointer';
  banner.textContent = text;
  banner.onclick = () => location.reload();
  document.body.append(banner);
}
