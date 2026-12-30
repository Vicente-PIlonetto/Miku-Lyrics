// Stands in for Wallpaper Engine: the app sends the song, the sound and the settings through here.
(() => {
  "use strict";
  const host = window.chrome && chrome.webview, on = {}, q = new URLSearchParams(location.search);
  const VIDEOS = { maxima: "dancer-alta.webm", alta: "dancer-alta.webm", media: "dancer-media.webm", leve: "dancer-leve.webm" };
  const quality = VIDEOS[q.get("q")] ? q.get("q") : "alta";
  window.App = { quality, solo: q.get("parte") === "mina", cut: q.get("corte") === "1", wallpaper: q.get("modo") === "papel", send: (t, d) => host && host.postMessage(Object.assign({ t }, d)) };
  const video = document.getElementById("miku-video"); let noVideo = false, sent = null, view = "tudo";
  // the dances do not come with the source code: without them everything else still works
  video.addEventListener("error", () => { if (App.cut) return location.replace(location.href.replace("&corte=1", "")); noVideo = true; if (sent) take.ajustes(sent); });
  video.src = App.cut ? "dancer-solo.webm" : VIDEOS[quality]; // cut: just her, without the frame behind
  document.body.classList.add("q-" + quality, App.wallpaper ? "papel" : "janela");
  if (App.solo) document.documentElement.classList.add("so-mina");
  if (App.cut) document.documentElement.classList.add("sem-moldura");

  window.wallpaperMediaIntegration = { PLAYBACK_STOPPED: 0, PLAYBACK_PLAYING: 1, PLAYBACK_PAUSED: 2 };
  for (const [name, key] of [["MediaProperties", "props"], ["MediaThumbnail", "thumb"], ["MediaTimeline", "time"], ["MediaPlayback", "state"], ["Audio", "audio"]])
    window["wallpaperRegister" + name + "Listener"] = (f) => { on[key] = f; };
  const fire = (k, e) => { if (on[k]) on[k](e); };

  const spec = new Float32Array(128);
  let last = {};
  const take = {
    audio(m) { // 64 bands, two characters each, bass to treble
      for (let i = 0; i < 64; i++) spec[i] = spec[i + 64] = ((m.b.charCodeAt(i * 2) - 48) * 64 + m.b.charCodeAt(i * 2 + 1) - 48) / 4095;
      fire("audio", spec);
    },
    media(m) {
      const fresh = m.title !== last.title || m.artist !== last.artist;
      if (fresh || m.thumb !== undefined) { if (m.thumb !== undefined || fresh) fire("thumb", { thumbnail: m.thumb || "" }); }
      if (m.playing !== last.playing) fire("state", { state: m.playing ? 1 : 2 });
      fire("time", { exact: true, position: m.pos, at: m.at, duration: m.dur, jump: fresh });
      if (fresh) fire("props", { title: m.title, artist: m.artist, albumTitle: m.album });
      last = m;
    },
    ajustes(m) {
      sent = m;
      const p = Object.assign({}, window.PADROES);
      for (const k in m.v) p[k] = { value: m.v[k] };
      if (quality === "leve") Object.assign(p, { letterEmphasis: { value: false }, glowStrength: { value: 0 }, mikuGlow: { value: 0 }, artShadow: { value: 40 } });
      if (quality === "media") Object.assign(p, { mikuGlow: { value: 60 } });
      if (App.cut) p.mikuGlow = { value: 0 };
      wallpaperPropertyListener.applyUserProperties(p);
      const show = p.mostrar ? p.mostrar.value : "tudo", all = !p.garotas || p.garotas.value;
      const here = show === "tudo" || show === "letra" || show === "mina";
      const girls = here && (p.comGarotas ? p.comGarotas.value : show === "tudo") && all && !noVideo && ["castMiku", "castEllen", "castKiana", "castRina"].some((k) => p[k].value);
      document.body.classList.toggle("sem-minas", !girls); Dance.set("off", !girls);
      document.body.classList.toggle("so-letra", show === "letra"); document.body.classList.toggle("so-capa", show === "capa");
      const still = !!(p.letraFixa && p.letraFixa.value);
      document.body.classList.toggle("letra-fixa", still); Dance.set("still", still); ScrollController.setPaged(still);
      if (show !== view) { view = show; dispatchEvent(new Event("resize")); LyricsEngine.forceSnap(); }
    },
    clique(m) { const b = document.elementFromPoint(m.x, m.y), c = b && b.closest("#controls button"); if (c) { c.classList.add("tocado"); setTimeout(() => c.classList.remove("tocado"), 180); c.click(); } },
  };
  if (host) host.addEventListener("message", (e) => { const f = take[e.data.t]; if (f) f(e.data); });

  if (!App.wallpaper) {
    let idle = 0;
    const awake = () => { document.body.classList.add("mexendo"); clearTimeout(idle); idle = setTimeout(() => document.body.classList.remove("mexendo"), 2500); };
    addEventListener("mousemove", awake);
    addEventListener("keydown", (e) => { if (e.key === "F11" || e.key === "Escape") { e.preventDefault(); App.send("tecla", { k: e.key }); } });
    addEventListener("mousedown", (e) => { if (e.button === 0 && !e.target.closest("button")) App.send("arrastar"); });
    addEventListener("dblclick", (e) => { if (!e.target.closest("button")) App.send("tecla", { k: "F11" }); });
    document.getElementById("engrenagem").addEventListener("click", () => App.send("menu"));
  }
  addEventListener("contextmenu", (e) => { e.preventDefault(); App.send("menu"); });
  addEventListener("dragover", (e) => e.preventDefault()); addEventListener("drop", (e) => e.preventDefault());
  addEventListener("load", () => App.send("pronto"));
})();
