// Motion study only. Existing art remains unchanged; progress is drawn as a UI overlay.
const fs = require('node:fs');
const path = require('node:path');
const sharp = require('sharp');

const root = path.resolve(__dirname, '../../..');
const W = 960;
const H = 540;
const FPS = 24;
const paper = '#fff9ed';
const ink = '#214c59';
const font = path.join(root, 'Assets/Resources/BeachDossier/NotoSansSC-Regular.ttf');
const output = path.join(__dirname, 'frames');
const clamp = value => Math.max(0, Math.min(1, value));
const ease = value => 1 - Math.pow(1 - clamp(value), 3);
const image = (data, x, y, w, h) => `<image href="data:image/png;base64,${data}" x="${x}" y="${y}" width="${w}" height="${h}"/>`;

async function textAsset(text, size, color) {
  const result = await sharp({ text: {
    text: `<span foreground="${color}">${text}</span>`,
    font: `Noto Sans SC ${size}`, fontfile: font, dpi: 72, rgba: true
  }}).png().toBuffer({ resolveWithObject: true });
  return { data: result.data.toString('base64'), width: result.info.width, height: result.info.height };
}

function slotContours(data, width) {
  const matches = new Set();
  for (let y = 145; y < 231; y++) {
    for (let x = 318; x < 424; x++) {
      const at = (y * width + x) * 4;
      const r = data[at], g = data[at + 1], b = data[at + 2], a = data[at + 3];
      if (a > 235 && r > 195 && g > 185 && b > 135 && r - b < 90) matches.add(y * width + x);
    }
  }
  const regions = [];
  while (matches.size) {
    const first = matches.values().next().value;
    const stack = [first];
    const region = [];
    matches.delete(first);
    while (stack.length) {
      const at = stack.pop();
      region.push([at % width, Math.floor(at / width)]);
      for (const neighbour of [at - 1, at + 1, at - width, at + width]) {
        if (matches.delete(neighbour)) stack.push(neighbour);
      }
    }
    if (region.length > 100) regions.push(region);
  }
  const largest = regions.sort((a, b) => b.length - a.length).slice(0, 3);
  if (largest.length !== 3) throw new Error(`Expected three crate seals, found ${largest.length}`);
  return largest.map(region => {
    const rows = new Map();
    for (const [x, y] of region) {
      if (!rows.has(y)) rows.set(y, []);
      rows.get(y).push(x);
    }
    const ys = [...rows.keys()].sort((a, b) => a - b);
    const left = ys.map(y => [Math.min(...rows.get(y)), y]);
    const right = ys.map(y => [Math.max(...rows.get(y)) + 1, y]).reverse();
    return {
      x: Math.min(...region.map(p => p[0])),
      top: ys[0], bottom: ys.at(-1) + 1,
      d: 'M' + left.concat(right).map(p => p.join(',')).join('L') + 'Z'
    };
  }).sort((a, b) => a.x - b.x);
}

function wave(y, time) {
  const points = [];
  for (let x = 0; x <= W; x += 16) {
    const height = Math.sin(x / 205 + time * 1.8) * 13 + Math.sin(x / 97 - time) * 3;
    points.push([x, y + height]);
  }
  return points;
}

function simulate(time, fast) {
  const enterStart = 0.35;
  const entered = enterStart + 0.32;
  const ready = fast ? 0.80 : 5.05;
  const exitStart = ready + 0.12;
  const exitEnd = exitStart + 0.34;
  let progress = 0;
  if (time > entered) {
    const t = clamp((time - entered) / (ready - entered));
    const samples = [[0, 0], [0.18, 0.12], [0.40, 0.43], [0.63, 0.60], [0.76, 0.60], [1, 0.91]];
    for (let i = 1; i < samples.length; i++) {
      if (t <= samples[i][0]) {
        const a = samples[i - 1], b = samples[i];
        progress = a[1] + (b[1] - a[1]) * ((t - a[0]) / (b[0] - a[0]));
        break;
      }
    }
  }
  if (time >= ready) progress = 1;
  return { enterStart, entered, ready, exitStart, exitEnd, progress };
}

async function main() {
  fs.mkdirSync(output, { recursive: true });
  const before = (await sharp(path.join(root, 'Assets/UI/Beach/BeachLobbyCoastalTown.png')).resize(W, H, { fit: 'cover' }).png().toBuffer()).toString('base64');
  const after = (await sharp(path.join(root, 'Docs/Testing/ObjectiveGuidance-20261027/HUD-Expanded-1600x900.png')).resize(W, H).png().toBuffer()).toString('base64');
  const art = [];
  for (let i = 0; i < 24; i++) {
    const file = path.join(root, `Assets/UI/Beach/Loading/Frames/CrabCrew_${String(i).padStart(2, '0')}.png`);
    const pixels = await sharp(file).ensureAlpha().raw().toBuffer({ resolveWithObject: true });
    art.push({ png: fs.readFileSync(file).toString('base64'), slots: slotContours(pixels.data, pixels.info.width) });
  }
  const labels = {};
  for (const [key, text, size, color] of [
    ['title', '小队正在搬补给', 32, ink],
    ['destination', '准备前往海岸', 19, '#647b7d'],
    ['busy', '正在准备战场…', 22, ink],
    ['entering', '正在进入海岸…', 22, ink],
    ['ready', '补给就绪，出发！', 22, ink],
    ['tip', '下一步 · 进入蓝圈，占领信标', 17, '#6b7e7d']
  ]) labels[key] = await textAsset(text, size, color);
  const centered = (key, y) => {
    const a = labels[key];
    return image(a.data, (W - a.width) / 2, y, a.width, a.height);
  };
  const checks = [];
  for (const fast of [false, true]) {
    const name = fast ? 'fast' : 'normal';
    const duration = fast ? 2.0 : 6.5;
    const folder = path.join(output, name);
    fs.mkdirSync(folder, { recursive: true });
    let previous = 0;
    for (let frame = 0; frame < Math.ceil(duration * FPS); frame++) {
      const time = frame / FPS;
      const state = simulate(time, fast);
      if (state.progress < previous) throw new Error('Progress reversed');
      previous = state.progress;
      const pose = art[Math.floor(time * 12) % 24];
      let slots = '';
      for (let i = 0; i < 3; i++) {
        const slot = pose.slots[i];
        const amount = clamp(state.progress * 3 - i);
        const y = slot.bottom - (slot.bottom - slot.top) * amount;
        slots += `<clipPath id="seal${i}"><path d="${slot.d}"/></clipPath><g clip-path="url(#seal${i})"><path d="${slot.d}" fill="#456c70"/><rect x="310" y="${y}" width="120" height="100" fill="#f4dfa9"/></g>`;
      }
      const drift = time > state.exitStart ? ease((time - state.exitStart) / 0.34) * 18 : 0;
      let surface = `<rect width="${W}" height="${H}" fill="${paper}"/>`;
      surface += centered('title', 65) + centered('destination', 112);
      surface += `<g transform="translate(${120 + drift} 155) scale(0.9375)">${image(pose.png, 0, 0, 768, 288)}${slots}</g>`;
      surface += centered(time >= state.ready ? 'ready' : state.progress >= 0.85 ? 'entering' : 'busy', 439);
      surface += centered('tip', 489);
      let background = time < state.ready ? before : after;
      let cover = '';
      let rim = '';
      if (time >= state.enterStart && time < state.entered) {
        const y = H + 22 - (H + 44) * ease((time - state.enterStart) / 0.32);
        const points = wave(y, time);
        cover = 'M0,' + H + 'L' + points.map(p => p.join(',')).join('L') + `L${W},${H}Z`;
        rim = `<path d="M${points.map(p => p.join(',')).join('L')}" fill="none" stroke="#628e87" stroke-width="9"/>`;
      } else if (time >= state.exitStart && time < state.exitEnd) {
        const y = H + 22 - (H + 44) * ease((time - state.exitStart) / 0.34);
        const points = wave(y, time);
        cover = 'M0,0L' + points.map(p => p.join(',')).join('L') + `L${W},0Z`;
        rim = `<path d="M${points.map(p => p.join(',')).join('L')}" fill="none" stroke="#628e87" stroke-width="9"/>`;
      } else if (time >= state.entered && time < state.exitEnd) cover = `M0,0H${W}V${H}H0Z`;
      const svg = `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="${W}" height="${H}">${image(background, 0, 0, W, H)}<clipPath id="curtain"><path d="${cover}"/></clipPath><g clip-path="url(#curtain)">${surface}${rim}</g></svg>`;
      await sharp(Buffer.from(svg)).png().toFile(path.join(folder, `${String(frame).padStart(4, '0')}.png`));
    }
    checks.push(`PASS ${name}: monotonic mock readiness, full cover on scene handoff, ${Math.ceil(duration * FPS)} frames, three contours per 24 original poses`);
  }
  const posterFrames = [24, 65, 124];
  const strip = await sharp({ create: { width: W, height: H * 3, channels: 4, background: paper } })
    .composite(posterFrames.map((f, i) => ({ input: path.join(output, 'normal', `${String(f).padStart(4, '0')}.png`), top: i * H, left: 0 }))).png().toBuffer();
  fs.writeFileSync(path.join(__dirname, 'progress-states.png'), strip);
  fs.writeFileSync(path.join(__dirname, 'preview-checks.txt'), checks.join('\n'));
  console.log(checks.join('\n'));
}

main().catch(error => { console.error(error); process.exitCode = 1; });
