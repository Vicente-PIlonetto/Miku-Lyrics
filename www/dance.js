// Miku dancer + beat tracking + stylised lyric motion.
window.Dance = (function () {
  "use strict";
  const BASE_BPM = 130.435;     // tempo of dancer.webm at playbackRate 1
  // every pose in dancer.webm, in file beats: who, where it starts, how long it is, first moment the
  // hips reach one side, time until they reach the other side, first swing that is safe to use
  const POSES = [
    ["miku", 0.0, 6.99, 0.474, 1.033, 0],
    ["miku", 6.993, 8.12, 0.859, 0.926, 0],
    ["miku", 15.109, 7.97, 0.429, 0.98, 0],
    ["miku", 23.08, 8.04, 0.069, 1.082, 1],
    ["miku", 31.123, 8.04, 0.296, 0.977, 0],
    ["miku", 39.167, 7.9, 0.597, 0.984, 0],
    ["miku", 47.065, 9.35, 0.85, 0.992, 0],
    ["miku", 56.413, 6.74, 0.494, 0.965, 0],
    ["miku", 63.152, 7.86, 0.842, 0.923, 0],
    ["miku", 71.015, 7.97, 0.868, 0.906, 0],
    ["miku", 78.986, 8.04, 0.759, 0.929, 0],
    ["miku", 87.029, 7.97, 0.031, 0.973, 1],
    ["ellen", 95.0, 7.21, 0.874, 0.928, 0],
    ["ellen", 102.21, 8.01, 0.335, 1.076, 0],
    ["ellen", 110.218, 8.01, 0.612, 1.032, 0],
    ["ellen", 118.225, 7.93, 0.66, 0.924, 0],
    ["ellen", 126.16, 7.86, 0.012, 1.028, 1],
    ["ellen", 134.022, 8.01, 0.017, 1.12, 1],
    ["ellen", 142.029, 6.63, 0.51, 1.032, 0],
    ["ellen", 148.66, 8.01, 0.034, 1.124, 1],
    ["ellen", 156.667, 8.01, 0.773, 1.012, 0],
    ["ellen", 164.674, 7.86, 0.324, 0.972, 0],
    ["ellen", 172.537, 15.18, 0.237, 1.136, 0],
    ["kiana", 187.718, 5.65, 0.744, 1.136, 0],
    ["kiana", 193.37, 9.06, 0.639, 1.132, 0],
    ["kiana", 202.428, 9.06, 1.075, 1.132, 0],
    ["kiana", 211.486, 9.09, 1.068, 1.132, 0],
    ["kiana", 220.58, 8.59, 0.075, 1.136, 1],
    ["rina", 229.167, 5.43, 0.735, 1.0499999999999998, 0],
    ["rina", 234.602, 11.96, 0.222, 1.1955, 0],
  ];
  // the video without the frame leaves out the poses that could not be cut out cleanly
  if (window.App && App.cut) {
    const skip = [8, 11, 14, 16, 17, 21], len = POSES.map((p, i) => (i + 1 < POSES.length ? POSES[i + 1][1] - p[1] : p[2])); let at = 0;
    const kept = POSES.map((p, i) => { if (skip.includes(i)) return null; const r = p.slice(); r[1] = at; at += len[i]; return r; }).filter(Boolean);
    POSES.splice(0, POSES.length, ...kept);
  }
  const HIPS = POSES.map((p) => [p[3], p[4]]), poseStart = (i) => POSES[i][1];
  const CAST = ["miku", "ellen", "kiana", "rina"], LIGHT = { miku: "24, 226, 255", ellen: "255, 60, 96", kiana: "120, 190, 255", rina: "255, 90, 106" };
  const FPS = 30, LEN = FPS * 9; // onset history
  const el = document.getElementById("miku");
  // two players: one dances, the other waits, already parked on the next pose
  let v = document.getElementById("miku-video"), spare = v.cloneNode();
  spare.id = "miku-video2"; v.after(spare);
  const cfg = { sync: true, motion: 1, bpm: 120, glow: 1, glowBeats: 2, walk: 8, pose: 4, hipMs: 0, turn: 16, bars: 0.7, off: false, still: false, color: [255, 255, 255], miku: true, ellen: true, kiana: true, rina: true };
  let pose = 0;
  // hip swings done so far: whole number = hips fully to one side, which must land on a beat
  const swings = () => (v.currentTime * BASE_BPM / 60 - poseStart(pose) - HIPS[pose][0]) / HIPS[pose][1];
  let hipBeat = 0;
  let asked = true, known = false, heard = false, lastLoud = 0, playing = true, bpm = 120, confident = false, beat = 0, rate = 0, last = performance.now();
  let prev = null, avg = 0, lastAudio = 0, tick = 0, flux = 0;
  const hist = new Float32Array(LEN); let head = 0, filled = 0, nextSample = 0, phaseErr = 0;

  // WE sends 128 bins (64 left + 64 right), low to high, about 30x per second.
  function onAudio(d) {
    if (!d || d.length < 128) return;
    lastAudio = performance.now();
    let f = 0, lvl = 0;
    if (!prev) prev = new Float32Array(64);
    for (let i = 0; i < 64; i++) {
      const x = Math.sqrt((d[i] + d[i + 64]) / 2 || 0);
      f += Math.max(0, x - prev[i]) * (i < 10 ? 2.5 : 0.5);
      prev[i] = x; lvl += x;
    }
    if (lvl > 0.02) lastLoud = lastAudio;
    for (let i = 0; i < 128; i++) spec[i] = d[i] || 0;
    flux = Math.max(flux, lvl > 0.02 ? f : 0);
  }

  function at(i) { return hist[(head - 1 - i + LEN * 2) % LEN]; } // i samples ago
  function sampleOnset(now) {
    if (now - nextSample > 500) nextSample = now;
    while (now >= nextSample) {
      avg += (flux - avg) * 0.04;
      hist[head] = Math.max(0, flux - avg); head = (head + 1) % LEN; filled = Math.min(LEN, filled + 1);
      flux = 0; nextSample += 1000 / FPS;
      if (++tick % 15 === 0 && filled > FPS * 5) estimate();
    }
  }
  function estimate() {
    const maxLag = FPS * 3 + 2, ac = new Float32Array(maxLag + 1); let zero = 1e-9;
    for (let i = 0; i < filled; i++) zero += at(i) * at(i);
    for (let l = 1; l <= maxLag; l++) { let s = 0; for (let i = 0; i + l < filled; i++) s += at(i) * at(i + l); ac[l] = s / zero * filled / (filled - l); }
    const g = (x) => { const i = x | 0, f = x - i; return i + 1 > maxLag ? 0 : ac[i] * (1 - f) + ac[i + 1] * f; };
    let best = 0, bb = 0, sum = 0, n = 0;
    for (let b = 80; b < 160; b += 0.5) {
      const lag = 60 / b * FPS;
      let s = (g(lag) + g(lag * 2) + g(lag * 3) * 0.7 + g(lag * 4)) / 3.7;
      sum += s; n++;
      s *= Math.exp(-0.5 * Math.pow(Math.log2(b / 118) / 0.6, 2));
      if (Math.abs(b - bpm) < 3) s *= 1.15; // stick to the current tempo
      if (s > best) { best = s; bb = b; }
    }
    confident = best > 0.08 && best > sum / n * 1.2;
    if (!confident) return;
    bpm += (bb - bpm) * (Math.abs(bb - bpm) < 4 ? 0.3 : 0.6);
    // where do the onsets fall inside a beat? steer our beat clock towards them
    const lag = 60 / bpm * FPS; let c = 0, s = 0;
    for (let i = 0; i < filled; i++) { const a = -i / lag * 2 * Math.PI, w = at(i) * Math.exp(-i / (FPS * 4)); c += Math.cos(a) * w; s += Math.sin(a) * w; }
    phaseErr = beat + Math.atan2(s, c) / (2 * Math.PI); // 0 when a beat is on an onset
    phaseErr -= Math.round(phaseErr);
    phaseErr = -phaseErr;
  }

  function wrap(x) { return x - Math.round(x); }
  function frame(now) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.1, (now - last) / 1000); last = now;
    // sound can play on another device (phone, speaker): then the PC is silent but the player still says "playing".
    // Trust the player when it reports its state; without that, silence means stop.
    const silent = now - lastLoud > 700;
    playing = asked && (known || !lastLoud || !silent);
    if (!silent) sampleOnset(now); else { flux = 0; phaseErr = 0; } // keep the last tempo instead of measuring silence
    if (confident) heard = true;
    const live = cfg.sync && confident && !silent && now - lastAudio < 2000;
    const tempo = live || (cfg.sync && silent && heard) ? bpm : cfg.bpm; tempoNow = tempo;
    if (playing) {
      const step = live ? phaseErr * Math.min(1, dt * 1.5) : 0;
      phaseErr -= step; beat += tempo / 60 * dt + step;
    }
    // dancer follows the beat clock: tempo ratio plus a gentle phase correction
    let want = 0;
    if (playing && !cfg.off) {
      hipBeat = beat + cfg.hipMs / 1000 * tempo / 60;
      want = tempo / BASE_BPM * HIPS[pose][1] * (1 + Math.max(-0.12, Math.min(0.12, wrap(hipBeat - swings()) * 0.4)));
    }
    rate = playing && !cfg.off ? rate + (want - rate) * Math.min(1, dt * 5) : 0;
    if (rate < 0.08) { if (!v.paused) v.pause(); }
    else {
      if (v.paused && v.readyState > 1) v.play().catch(() => {});
      const q = Math.max(0.1, Math.min(3, Math.round(rate * 50) / 50)), diff = Math.abs(v.playbackRate - q);
      // changing the speed makes the player hiccup, so do it rarely
      if (diff > 0.15 || (diff > 0.015 && now - rateAt > 1500)) { v.playbackRate = q; rateAt = now; }
    }
    const p = beat - Math.floor(beat), hit = playing ? Math.exp(-p * 4.5) : 0;
    poses(); stage(now, dt, hit); bars(dt, silent);
    // soft breathing glow, one cycle every glowBeats beats (peak on the beat)
    const g = playing ? 0.5 + 0.5 * Math.cos(beat / cfg.glowBeats * 2 * Math.PI) : 0;
    glow += (g - glow) * Math.min(1, dt * 8);
    el.style.setProperty("--glow", (glow * cfg.glow).toFixed(3));
    lyrics(hit); render(dt);
  }

  // ---- poses: the file holds 12 of them, cut on beats 0, 7, 15, 23... 87 (95 in total)
  let who = "miku", parked = false, rolling = false, poseBeat = 0, swaps = 0, missed = 0, nextPose = 0, held = 0, tempoNow = 120;
  const bags = {};
  function nextWho(change) { // the dancers take turns, in order, skipping those switched off
    const on = CAST.filter((c) => cfg[c]); if (!on.length) return "miku";
    if (!on.includes(who)) return on[0];
    return change ? on[(on.indexOf(who) + 1) % on.length] : who;
  }
  let parkAt = 0;
  const PREROLL = 0.1; // beats: the spare player starts this early so it is already moving when shown
  const span = () => Math.min(4, cfg.pose); // a pose lasts 4 swings safely; longer ones repeat the same swings
  function park() { // send the spare player to a moment where the hips are fully to one side
    const n = span(), at = (Math.floor(hipBeat / n) + 1) * n; let m = 0; // beat of the coming swap
    const w = nextWho(cfg.turn && at % cfg.turn === 0);
    held += n;
    if (w === who && held < cfg.pose) { nextPose = pose; m = lastM; } // same pose again, same swing: no visible cut
    else {
      held = 0;
      let bag = bags[w];
      if (!bag || !bag.length) {
        bag = bags[w] = POSES.map((p, i) => (p[0] === w ? i : -1)).filter((i) => i >= 0).sort(() => Math.random() - 0.5);
        if (bag.length > 1 && bag[bag.length - 1] === nextPose) bag.reverse();
      }
      nextPose = bag.pop();
      const [, , len, first, step, lo] = POSES[nextPose], free = Math.floor((len - 0.1 - first) / step) - n;
      m = lo + Math.floor(Math.random() * (Math.max(0, free - lo) + 1));
    }
    lastM = m;
    spare.pause();
    spare.currentTime = Math.max(0, (poseStart(nextPose) + HIPS[nextPose][0] + (m - PREROLL) * HIPS[nextPose][1]) * 60 / BASE_BPM);
    parked = true; rolling = false;
  }
  let lastM = 0;
  function poses() {
    if (v.readyState < 2 || spare.readyState < 1) return;
    if (!parked && !cfg.off && performance.now() >= parkAt) park();
    if (!playing || cfg.off) { if (rolling) { spare.pause(); rolling = false; } return; }
    const nb = Math.floor(hipBeat), ready = parked && !spare.seeking && spare.readyState > 2;
    if (!rolling && ready && (nb + 1) % span() === 0 && hipBeat - nb > 1 - PREROLL) { spare.playbackRate = Math.max(0.1, Math.min(3, tempoNow / BASE_BPM * HIPS[nextPose][1])); spare.play().catch(() => {}); rolling = true; }
    if (nb <= poseBeat) return;
    poseBeat = nb;
    if (nb % span()) return;
    if (!ready) { missed++; return; }
    const old = v; v = spare; spare = old; pose = nextPose; if (who !== POSES[pose][0]) { who = POSES[pose][0]; el.style.setProperty("--light", LIGHT[who]); } rate = v.playbackRate; rateAt = performance.now(); swaps++;
    if (v.paused) v.play().catch(() => {});
    take(v.currentTime);
    // seeking is the heavy part: do it half a beat later, away from the swap itself
    const now0 = performance.now(); spare.pause(); parked = rolling = false; parkAt = now0 + 30000 / tempoNow;
  }

  // ---- places: Miku vanishes and pops up somewhere else on the beat. The cover never moves;
  // the lyrics only change side when she needs their spot.
  // side R = right edge, C = next to the cover; fx / fy = where in the free room; size = scale
  const SPOTS = [
    { side: "R", fx: 0.5, fy: 0, size: 1 }, { side: "R", fx: 1, fy: 0.95, size: 0.72 },
    { side: "C", fx: 0.5, fy: 0, size: 1 }, { side: "C", fx: 0, fy: 0.9, size: 0.74 },
    { side: "R", fx: 0, fy: 0.45, size: 0.8 }, { side: "C", fx: 1, fy: 0.3, size: 0.82 },
  ];
  const $ = (id) => document.getElementById(id);
  const left = $("left"), right = $("right"), view = $("lyrics-viewport"), stageEl = $("stage");
  let measured = -1e9, spot = 0, pos = null, since = 9, lastBeat = 0, lastNb = 0, sideMoved = false, showM = 1, showL = 1, nextSide = null;
  function place(i) {
    const vw = innerWidth, cs = getComputedStyle(el), ox = new DOMMatrix(getComputedStyle(stageEl).transform).m41;
    const mx = parseFloat(cs.getPropertyValue("--miku-x")) * vw / 100 || 0, w = el.offsetWidth, p = SPOTS[i];
    const end = left.offsetLeft + ox + left.offsetWidth, home = right.offsetLeft + ox, wl = view.offsetWidth;
    // she shrinks when the window is too narrow for her and the lyrics side by side: she never covers the text
    if (App.solo) return { side: "R", x: 0, y: 0, size: 1, L: 0 }; // alone in her window: she fills it, the window is what moves
    const GAP = 18, fit = Math.max(0.3, Math.min(1, (vw - mx - home - wl - GAP) / w)), full = w * fit, size = p.size * fit;
    const pad = (vw - end - full - wl) / 3, swap = p.side === "C" && pad >= GAP && !cfg.still; // too little room, or lyrics that must not move: stay on the right
    const slot = swap ? end + pad : vw - mx - full;
    const room = Math.max(0, innerHeight - (parseFloat(cs.bottom) || 0) - el.offsetHeight * size);
    // the box is scaled around its middle, so half of what it loses is taken off the left
    return { side: swap ? "C" : "R", x: slot + (full - w * size) * p.fx - w * (1 - size) / 2, y: -room * p.fy, size, L: swap ? slot + full + pad - home : 0 };
  }
  function go(i) {
    const was = pos && pos.side; spot = i; pos = place(i); since = 0; sideMoved = was !== pos.side;
  }
  const clamp01 = (t) => Math.max(0, Math.min(1, t)), back = (t) => 1 + 2.7 * Math.pow(t - 1, 3) + 1.7 * Math.pow(t - 1, 2);
  function stage(now, dt, hit) {
    if (cfg.off) { // nobody on stage: the lyrics stay in their own place
      right.style.transform = right.style.opacity = ""; el.style.opacity = "0";
      pos = null; since = 0; sideMoved = false; nextSide = null; lastBeat = beat; lastNb = Math.floor(beat); return;
    }
    if (!pos || now - measured > 1000) { measured = now; pos = place(spot); }
    const nb = Math.floor(beat), next = (spot + 1) % SPOTS.length;
    since += playing ? Math.max(0, beat - lastBeat) : dt * 2; lastBeat = beat; // a pause never leaves her hidden
    if (playing && cfg.walk && nb > lastNb && nb % cfg.walk === 0) { go(next); if (App.solo) { App.send("pular"); since = -0.15; } } // still hidden while the window jumps
    lastNb = Math.max(lastNb, nb);
    if (!cfg.walk && spot) go(0);
    const soon = playing && cfg.walk && (nb + 1) % cfg.walk === 0 && since > 1 ? beat - nb : 0; // last beat before a change
    const inM = clamp01(since / 0.45), outM = clamp01((soon - 0.7) / 0.3);
    showM = Math.min(inM * 2.5, 1) * (1 - outM);
    const grow = (0.6 + 0.4 * back(inM)) * (1 - 0.3 * outM * outM);
    showL = Math.min(sideMoved ? clamp01(since / 0.3) : 1, nextSide && nextSide !== pos.side ? 1 - clamp01((soon - 0.8) / 0.2) : 1);
    if (soon && !nextSide) nextSide = place(next).side; else if (!soon) nextSide = null;
    el.style.opacity = showM.toFixed(3);
    el.style.transform = `translate3d(${pos.x.toFixed(1)}px, ${pos.y.toFixed(1)}px, 0) scale(${(pos.size * grow * (1 + hit * 0.018)).toFixed(4)})`;
    right.style.transform = `translate3d(${pos.L.toFixed(1)}px, 0, 0)`;
    right.style.opacity = showL < 1 ? showL.toFixed(3) : "";
  }

  // ---- beat bars: one bar per band as the PC hears it, bass on the left to treble on the right.
  // They follow the sound itself, not the beat clock. With the sound on another device the PC hears nothing,
  // so there are no bars: made-up ones would never match the song.
  const BARS = 64, spec = new Float32Array(128), lvls = new Float32Array(BARS), bc = $("bars"), b2 = bc.getContext("2d");
  let peak = 0.2, blank = true, fillKey = "", fill = null; const tint = [255, 255, 255];
  // same hue as the cover, but strong enough to stand out on a background made of that same cover
  const vivid = (c) => { const lo = Math.min(...c), hi = Math.max(...c, 1), cut = hi - lo > hi * 0.12 ? lo * 0.6 : 0; return c.map((x) => (x - cut) * 255 / (hi - cut)); };
  function bars(dt, silent) {
    let top = 0, max = 0;
    if (!silent) { for (let i = 0; i < BARS; i++) top = Math.max(top, (spec[i] + spec[i + 64]) / 2); peak = Math.max(0.05, top, peak * (1 - dt * 0.1)); }
    const fall = Math.exp(-dt * 11);
    for (let i = 0; i < BARS; i++) {
      let x = 0;
      if (playing && !silent) x = Math.pow(Math.min(1, (spec[i] + spec[i + 64]) / 2 / peak), 0.8);
      lvls[i] = Math.max(x, lvls[i] * fall); // up at once, down quickly
      max = Math.max(max, lvls[i]);
    }
    if (max < 0.004 || !cfg.bars) { if (!blank) { b2.clearRect(0, 0, bc.width, bc.height); blank = true; } return; }
    const W = innerWidth, H = Math.round(innerHeight * 0.23); // half height, stretched by CSS: fewer pixels to move
    if (bc.width !== W || bc.height !== H) { bc.width = W; bc.height = H; fillKey = ""; }
    for (let c = 0; c < 3; c++) tint[c] += (vivid(cfg.color)[c] - tint[c]) * Math.min(1, dt * 3); // follows the album cover
    const rgb = tint.map(Math.round).join(", ");
    if (fillKey !== rgb) { fillKey = rgb; fill = b2.createLinearGradient(0, 0, 0, H); fill.addColorStop(0, `rgba(${rgb}, 1)`); fill.addColorStop(1, `rgba(${rgb}, .6)`); }
    b2.clearRect(0, 0, W, H); b2.fillStyle = fill;
    const step = W / BARS, w = Math.max(2, Math.round(step * 0.62));
    for (let i = 0; i < BARS; i++) { const h = Math.max(1, lvls[i] * H * cfg.bars); b2.fillRect(Math.round(i * step + (step - w) / 2), H - h, w, h); }
    blank = false;
  }

  let onBeat = 0;
  function lyrics(hit) {
    // words hop together, exactly on the beat; with the PC silent there is no beat to hear, so they stay put
    onBeat += ((playing && confident && performance.now() - lastLoud < 700 ? 1 : 0) - onBeat) * 0.05;
    hit *= onBeat;
    const m = playing ? cfg.motion : 0;
    const sway = Math.sin(beat * Math.PI / 2);
    // lyrics without timing: nobody knows which word is being sung, so the whole block dances (one cheap move)
    const block = !cfg.still && !App.solo && !!document.querySelector("#lyrics-content > .line.is-loose");
    view.style.scale = block ? (1 + hit * 0.03 * m).toFixed(4) : "";
    view.style.rotate = block ? (sway * m * 0.7).toFixed(3) + "deg" : "";
    view.style.willChange = block ? "scale, rotate" : "";
    if (cfg.still) return;
    // only on the lines being sung: on the whole list it restyled every letter of the song each frame
    for (const l of document.querySelectorAll("#lyrics-content .line.is-live")) l.style.setProperty("--sway", (sway * m).toFixed(3));
    const line = document.querySelector("#lyrics-content .line.is-live:not(.bg-line)");
    if (!line) return;
    line.style.setProperty("--pop", (1 + hit * 0.035 * m).toFixed(4));
    const w = line.__wg || (line.__wg = line.querySelectorAll(".wg"));
    for (let i = 0; i < w.length; i++) {
      w[i].style.transform = `translateY(${(-hit * 0.13 * m).toFixed(3)}em)`;
    }
  }

  // Draw through a canvas so the empty frames between poses are never shown.
  let glow = 0, frames = 0, rateAt = 0;
  // dancer.webm holds the colour on top and the transparency mask below; the GPU joins them.
  const cv = document.getElementById("miku-canvas");
  const gl = cv.getContext("webgl", { alpha: true, antialias: false, depth: false, premultipliedAlpha: true });
  const tex = []; let uK = null, top = 0, tB = -1, fresh = false;
  function setupGL() {
    const sh = (t, c) => { const o = gl.createShader(t); gl.shaderSource(o, c); gl.compileShader(o); gl.attachShader(pr, o); };
    const pr = gl.createProgram();
    sh(gl.VERTEX_SHADER, "attribute vec2 p;varying vec2 u;void main(){u=vec2(p.x*.5+.5,.5-p.y*.5);gl_Position=vec4(p,0.,1.);}");
    sh(gl.FRAGMENT_SHADER, "precision mediump float;varying vec2 u;uniform sampler2D t,o;uniform float k;vec4 g(sampler2D s){float y=clamp(u.y,.002,.998)*.5;float a=smoothstep(.08,.92,texture2D(s,vec2(u.x,y+.5)).r);return vec4(texture2D(s,vec2(u.x,y)).rgb*a,a);}void main(){gl_FragColor=mix(g(o),g(t),k);}");
    gl.linkProgram(pr); gl.useProgram(pr);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0); gl.bindAttribLocation(pr, 0, "p"); gl.linkProgram(pr); gl.useProgram(pr);
    gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    for (let n = 0; n < 2; n++) {
      gl.bindTexture(gl.TEXTURE_2D, tex[n] = gl.createTexture());
      for (const k of [gl.TEXTURE_WRAP_S, gl.TEXTURE_WRAP_T]) gl.texParameteri(gl.TEXTURE_2D, k, gl.CLAMP_TO_EDGE);
      for (const k of [gl.TEXTURE_MIN_FILTER, gl.TEXTURE_MAG_FILTER]) gl.texParameteri(gl.TEXTURE_2D, k, gl.LINEAR);
    }
    gl.uniform1i(gl.getUniformLocation(pr, "o"), 1); uK = gl.getUniformLocation(pr, "k"); tB = -1;
  }
  setupGL();
  cv.addEventListener("webglcontextlost", (e) => e.preventDefault());
  cv.addEventListener("webglcontextrestored", setupGL);
  // The file has 120 frames per second of its own time, so even a slow song leaves more than 60 real ones:
  // the newest frame is shown as it is, never a mix of two.
  function take(t) { // a new frame of the dancer on stage, t = its time in the file
    gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, tex[top]);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGB, gl.RGB, gl.UNSIGNED_BYTE, v);
    if (t !== tB) fresh = true; tB = t;
  }
  function render() {
    if (!fresh) return;
    fresh = false; gl.uniform1f(uK, 1); gl.drawArrays(gl.TRIANGLES, 0, 3); frames++;
  }
  for (const p of [v, spare]) { const paint = (n, d) => { p.requestVideoFrameCallback(paint); if (p === v) take(d.mediaTime); }; p.requestVideoFrameCallback(paint); }

  requestAnimationFrame(frame);
  return {
    onAudio, go,
    setPlaying: (p, k) => { asked = !!p; known = !!k; },
    newTrack: () => { filled = 0; head = 0; confident = false; phaseErr = 0; },
    set: (k, x) => { if (k === "still" && x !== cfg.still) pos = null; cfg[k] = x; },
    debug: () => ({ bpm: +bpm.toFixed(1), confident, playing, silent: performance.now() - lastLoud > 700, beat, rate: +rate.toFixed(2), vt: v.currentTime, spot: spot + (pos ? pos.side : ""), paused: v.paused, err: v.error && v.error.message, frames, swaps, missed, pose, who, off: +wrap(hipBeat - swings()).toFixed(3) }),
  };
})();
