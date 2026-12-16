// SVG drawings are authored on a 24-unit grid. Shift the frame for artwork whose bounds are off-center.
// The play triangle keeps its optical offset.
const iconOffsets = {
  brush: [0, 0.5],
  car: [0, 1],
  check: [0, -0.5],
  clapperboard: [-0.5, -0.5],
  'cloud-lightning': [0, 0.5],
  'cloud-rain': [0, 0.5],
  coffee: [0.5, -0.5],
  droplet: [0, 0.5],
  flame: [0, 0.5],
  folder: [0, -0.5],
  'folder-open': [0, -0.5],
  folders: [0, 0.5],
  github: [-1, 0],
  house: [0, -0.5],
  laptop: [0, 0.5],
  leaf: [-0.5, -0.5],
  'log-out': [1, 0],
  'music-2': [-0.5, 0],
  projector: [0, -0.5],
  scissors: [-0.5, 0],
  sprout: [-0.5, 0],
  star: [0, -0.5],
  'volume-1': [-2.5, 0],
  wifi: [0, 0.5],
  wrench: [0.5, -0.5],
};

window.PhoneBoxIconViewBox = (name) =>
  Object.prototype.hasOwnProperty.call(iconOffsets, name) ? iconOffsets[name].join(' ') + ' 24 24' : '0 0 24 24';

// The glyph colour on a key's tile (iconStyle "tile"): white, or near black when the key's colour is too light for white
// to read on it (under the 3:1 WCAG asks of graphics). The colour is resolved by the browser, so a name (white), rgb(),
// hsl() and the like count as well as #rgb / #rrggbb; text that is not a colour gets white.
let tileCtx;
const tileFgCache = new Map();
// What a translucent key colour sits on: the page's own background (the key and the tile are drawn over it), or the dark
// key surface where the page has none.
const rgbOf = (v) => /^rgba?\(\s*(\d+),\s*(\d+),\s*(\d+)(?:,\s*([\d.]+))?/i.exec(v);
const tileBackdrop = () => {
  for (const el of [document.body, document.documentElement]) {
    const m = el && rgbOf(getComputedStyle(el).backgroundColor);
    if (m && (m[4] === undefined || +m[4] > 0)) return [+m[1], +m[2], +m[3]];
  }
  return [17, 21, 27];
};
window.PhoneBoxTileFg = (color) => {
  const text = String(color == null ? '' : color).trim();
  if (tileFgCache.has(text)) return tileFgCache.get(text);
  let rgb = null, alpha = 1;
  try {
    if (!tileCtx) tileCtx = document.createElement('canvas').getContext('2d');
    tileCtx.fillStyle = '#010203'; // a text that is not a colour leaves this in place
    tileCtx.fillStyle = text;
    // "#rrggbb" for an opaque colour, "rgba(r, g, b, a)" otherwise
    const v = tileCtx.fillStyle, hex = /^#([0-9a-f]{6})$/i.exec(v), fn = rgbOf(v);
    if (hex) rgb = [0, 2, 4].map((i) => parseInt(hex[1].slice(i, i + 2), 16));
    else if (fn) { rgb = [+fn[1], +fn[2], +fn[3]]; if (fn[4] !== undefined) alpha = Math.max(0, Math.min(1, +fn[4])); }
    if (rgb && v === '#010203' && text.toLowerCase() !== '#010203') rgb = null;
  } catch (_) { rgb = null; }
  let fg = '#fff';
  if (rgb) {
    // a translucent colour is measured as it looks: over the page behind it, not as if it were solid
    if (alpha < 1) { const back = tileBackdrop(); rgb = rgb.map((c, i) => Math.round(c * alpha + back[i] * (1 - alpha))); }
    const lin = (c) => { c /= 255; return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4); };
    const l = 0.2126 * lin(rgb[0]) + 0.7152 * lin(rgb[1]) + 0.0722 * lin(rgb[2]);
    fg = 1.05 / (l + 0.05) >= 3 ? '#fff' : '#111827'; // white while it keeps the 3:1 an icon needs, else #111827
  }
  if (alpha === 1) { // what a translucent colour looks like depends on the theme, so only solid ones are remembered
    if (tileFgCache.size > 200) tileFgCache.clear();
    tileFgCache.set(text, fg);
  }
  return fg;
};
