// MinenkoY
// Built-in lyrics path (no install required): reads the currently playing track
// from Wallpaper Engine's native media integration (Windows SMTC) and fetches
// LINE-synced lyrics straight from LRCLIB in the browser - no Spicetify, no relay.
// Word-by-word (syllable) sync still comes only from the Spotify/Spicetify bridge;
// this path is the automatic fallback when the bridge is not running.
window.MediaNative = (function () {
  "use strict";

  var handler = null;              // app.js callback, receives bridge-shaped messages
  var cur = { title: "", artist: "", album: "", coverUrl: "", durationMs: 0 };
  var lastKey = "";
  var isPlaying = true;
  var knowsState = false; // the player told us itself whether it is playing
  // Playback clock: position posMs was true at local time posAt.
  // Players announce their position only now and then (Spotify: every 4.5 s). Wallpaper Engine looks
  // once a second and passes on the last announced position, cut to whole seconds, so the same number
  // repeats and gets old. Only a number that just changed is fresh: it is 0 to 2.1 s behind (0-1 s
  // rounding, 0-1 s waiting). Every fresh report narrows the range the real position can be in.
  var MAXLAG = 2100, exact = false;
  var posMs = 0, posAt = Date.now(), reports = [], jumpAt = 0, lastP = -1, prevDur = 0;
  function nowPos() { return posMs + (isPlaying ? Date.now() - posAt : 0); }
  function setClock(p) { posMs = Math.max(0, p); posAt = Date.now(); }
  // each report says: position - local time is between lo and hi
  function bounds() {
    var lo = -Infinity, hi = Infinity;
    reports.forEach(function (r) { lo = Math.max(lo, r.lo); hi = Math.min(hi, r.hi); });
    return { lo: lo, hi: hi };
  }
  function add(r) {
    reports.push(r); if (reports.length > 3) reports.shift();
    // a report that contradicts older ones wins: seek, or the sound moved to the phone and the position shifted
    var b = bounds(); while (reports.length > 1 && b.lo > b.hi + 40) { reports.shift(); b = bounds(); }
    setClock((b.lo + b.hi) / 2 + Date.now());
  }
  // a song starting: nothing is rounded off, only Wallpaper Engine's look once a second is late
  function songStart(dur) {
    var now = Date.now(), r = { lo: -now, hi: 1100 - now }, b = bounds();
    if (reports.length > 1 && dur) { // the one before ran to its end: its clock tells when this one began
      var lo = Math.max(r.lo, b.lo - dur - (dur % 1000 ? 0 : 1000)), hi = Math.min(r.hi, b.hi - dur); // whole seconds = length was cut
      if (hi >= lo) r = { lo: lo, hi: hi };
    }
    reports = []; jumpAt = now; lastP = 0; add(r);
  }
  function onReport(p) {
    if (p === lastP) return;
    var now = Date.now(), first = lastP < 0;
    if (p === 0 && isPlaying && !first) { songStart(prevDur); return; }
    lastP = p;
    if (!isPlaying) { if (Math.abs(p + 500 - posMs) > 1500) { setClock(p + 500); reports = []; } return; }
    if (first) { setClock(p + 2000); return; } // on load the report is an old one
    add({ lo: p - now, hi: p - now + MAXLAG });
  }
  function onPlayState(playing) {
    setClock(nowPos()); // freeze or resume from the real spot, not from an old report
    if (playing && !isPlaying) { var o = posMs - Date.now(); reports = [{ lo: o - MAXLAG / 2, hi: o + MAXLAG / 2 }]; }
    isPlaying = playing;
  }
  var fetchToken = 0;
  var haveDuration = false;

  // WE timeline/duration can arrive in seconds or ms; normalize to ms.
  function toMs(v) {
    v = Number(v) || 0;
    if (v <= 0) return 0;
    return v < 10000 ? Math.round(v * 1000) : Math.round(v);
  }

  function computePlaying(state) {
    var WM = window.wallpaperMediaIntegration;
    if (WM) {
      if (state === WM.PLAYBACK_PLAYING) return true;
      if (state === WM.PLAYBACK_PAUSED || state === WM.PLAYBACK_STOPPED) return false;
    }
    // Unknown enum: assume playing unless it is clearly a "stopped/paused" 0.
    return state !== 0 && state !== false;
  }

  function normThumb(t) {
    if (!t) return "";
    t = String(t);
    if (/^(data:|https?:|file:)/i.test(t)) return t;   // already a URL
    return "data:image/png;base64," + t;               // raw base64 from WE
  }

  // ---- LRCLIB (public API, CORS-open) ---------------------------------------
  function parseLrc(text) {
    var rows = [], re = /^\[(\d+):(\d+(?:\.\d+)?)\](.*)$/;
    var lines = String(text).split(/\r?\n/);
    for (var i = 0; i < lines.length; i++) {
      var m = re.exec(lines[i]);
      if (!m) continue;
      rows.push({
        startMs: Math.round((Number(m[1]) * 60 + Number(m[2])) * 1000),
        text: m[3].trim(),
      });
    }
    return rows;
  }

  function buildLines(rows, durationMs) {
    var out = [];
    for (var i = 0; i < rows.length; i++) {
      if (!rows[i].text) continue;
      var endMs = i < rows.length - 1
        ? rows[i + 1].startMs
        : (durationMs || rows[i].startMs + 4000);
      var t = rows[i].text;
      var bg = t.length > 1 && t.charAt(0) === "(" && t.charAt(t.length - 1) === ")";
      out.push({ startMs: rows[i].startMs, endMs: endMs, text: t, isBackground: bg, words: [] });
    }
    return out;
  }

  // LRCLIB has no word-level timing -> always line ("line") or unsynced ("static").
  function toLyrics(data, durationMs) {
    if (!data || data.instrumental) return null;
    if (data.syncedLyrics) {
      var lines = buildLines(parseLrc(data.syncedLyrics), durationMs);
      if (lines.length) return { type: "line", lines: lines };
    }
    if (data.plainLyrics) {
      var pl = String(data.plainLyrics).split(/\r?\n/)
        .filter(function (x) { return x.trim(); })
        .map(function (x, i) {
          return { startMs: i, endMs: i + 1, text: x.trim(), isBackground: false, words: [] };
        });
      if (pl.length) return { type: "static", lines: pl };
    }
    return null;
  }

  function q(s) { return encodeURIComponent(s || ""); }

  function fetchLyrics(artist, track, album, durationMs) {
    if (!artist || !track || (window.App && App.solo)) return Promise.resolve(null);
    var durSec = durationMs ? Math.round(durationMs / 1000) : 0;
    var getUrl = "https://lrclib.net/api/get?artist_name=" + q(artist) +
      "&track_name=" + q(track) +
      (album ? "&album_name=" + q(album) : "") +
      (durSec ? "&duration=" + durSec : "");
    var exactMatch = fetch(getUrl).then(function (r) { return r.ok ? r.json() : null; }).catch(function () { return null; });
    return exactMatch.then(function (d) {
      if (d && (d.syncedLyrics || d.instrumental)) return toLyrics(d, durationMs);
      // Nothing, or only plain text: other people often sent a timed version under a slightly different name.
      return searchLyrics(artist, track, durSec).then(function (found) {
        if (found.timed) return toLyrics(found.timed, durationMs);
        var simpleA = simpleArtist(artist), simpleT = simpleTitle(track);
        if (simpleA === artist && simpleT === track) return toLyrics(d || found.plain, durationMs);
        return searchLyrics(simpleA, simpleT, durSec).then(function (again) {
          return toLyrics(again.timed || d || found.plain || again.plain, durationMs);
        });
      });
    }).catch(function () { return null; });
  }

  function simpleTitle(t) { return String(t).replace(/\s*[\(\[][^\)\]]*(feat|ft\.|com |with |remaster|prod)[^\)\]]*[\)\]]/ig, "").replace(/\s+(feat\.?|ft\.)\s.*$/i, "").replace(/\s+-\s+.*remaster.*$/i, "").trim() || t; }
  function simpleArtist(a) { return String(a).split(/\s*(?:,|;|&|\u2022|\/|\sfeat\.?\s|\sft\.\s)\s*/i)[0].trim() || a; }
  function plainKey(t) { return simpleTitle(t).toLowerCase().normalize("NFD").replace(/[^a-z0-9\u0400-\uffff]/g, ""); }

  // Best timed and best plain version. A timed one only counts if it is the same recording:
  // same title and nearly the same length, otherwise the words would light up at the wrong moment.
  function searchLyrics(artist, track, durSec) {
    return fetch("https://lrclib.net/api/search?artist_name=" + q(artist) + "&track_name=" + q(track))
      .then(function (r) { return r.ok ? r.json() : []; })
      .catch(function () { return []; })
      .then(function (list) {
        var out = { timed: null, plain: null }, bt = Infinity, bp = Infinity;
        (Array.isArray(list) ? list : []).forEach(function (x) {
          var off = durSec ? Math.abs((x.duration || 0) - durSec) : 0;
          if (off < bp) { bp = off; out.plain = x; }
          if (x.syncedLyrics && off <= 3 && off < bt && plainKey(x.trackName) === plainKey(track)) { bt = off; out.timed = x; }
        });
        return out;
      });
  }

  // ---- emit to app.js -------------------------------------------------------
  function trackObj() {
    return {
      title: cur.title, artist: cur.artist, album: cur.album,
      coverUrl: cur.coverUrl, durationMs: cur.durationMs,
    };
  }

  function emitMeta() {
    if (handler && cur.title) {
      handler({ track: trackObj(), position: nowPos(), isPlaying: isPlaying, timestamp: Date.now(), lyrics: pendingLyrics });
    }
  }

  var pendingLyrics = null;

  function onNewTrack() {
    var key = cur.title + "|" + cur.artist;
    if (!cur.title || key === lastKey) { emitMeta(); return; }
    // the "0:00" report can come before the new title: keep the clock then
    if (!exact && lastKey && Date.now() - jumpAt > 3000) { if (isPlaying) songStart(cur.durationMs); else { setClock(0); reports = []; } }
    lastKey = key;
    pendingLyrics = null;
    var myTok = ++fetchToken;
    emitMeta(); // show title/cover/progress immediately, lyrics follow
    fetchLyrics(cur.artist, cur.title, cur.album, cur.durationMs).then(function (lyrics) {
      if (myTok !== fetchToken) return;          // a newer track won
      pendingLyrics = lyrics;
      emitMeta();                                // now with lyrics
    });
  }

  function emitPosition() {
    if (handler && cur.title) {
      handler({ position: nowPos(), isPlaying: isPlaying, timestamp: Date.now() });
    }
  }

  // ---- Wallpaper Engine media listeners -------------------------------------
  // WE exposes media via register FUNCTIONS (window.wallpaperRegisterMedia*Listener),
  // and each callback receives the event object directly. Timeline values are in
  // seconds; thumbnail is a raw base64 PNG string.
  function register() {
    var w = window;
    if (typeof w.wallpaperRegisterMediaPropertiesListener === "function") {
      w.wallpaperRegisterMediaPropertiesListener(function (e) {
        e = e || {};
        cur.title = e.title || "";
        cur.artist = e.artist || e.albumArtist || "";
        cur.album = e.albumTitle || "";
        onNewTrack();
      });
    }
    if (typeof w.wallpaperRegisterMediaThumbnailListener === "function") {
      w.wallpaperRegisterMediaThumbnailListener(function (e) {
        e = e || {};
        cur.coverUrl = normThumb(e.thumbnail);
        emitMeta();
      });
    }
    if (typeof w.wallpaperRegisterMediaTimelineListener === "function") {
      w.wallpaperRegisterMediaTimelineListener(function (e) {
        e = e || {};
        if (e.exact) {
          exact = true;
          if (e.duration) cur.durationMs = Math.round(e.duration * 1000);
          var p = e.position * 1000 + (isPlaying ? Date.now() - e.at : 0), d = p - nowPos();
          setClock(e.jump || Math.abs(d) > 400 || !isPlaying ? p : nowPos() + d * 0.3);
          if (!e.jump) emitPosition();
          return;
        }
        var dur = toMs(e.duration);
        prevDur = cur.durationMs; // length of the song this report may be ending
        if (dur) { cur.durationMs = dur; if (!haveDuration) { haveDuration = true; emitMeta(); } }
        onReport((Number(e.position) || 0) * 1000);
        emitPosition();
      });
    }
    if (typeof w.wallpaperRegisterMediaPlaybackListener === "function") {
      w.wallpaperRegisterMediaPlaybackListener(function (e) {
        e = e || {};
        knowsState = true;
        onPlayState(computePlaying(e.state));
        emitPosition();
      });
    }
  }

  return {
    start: function (cb) { handler = cb; register(); },
    knowsState: function () { return knowsState; },
    // true if WE actually delivered a real track through the native path
    hasTrack: function () { return !!cur.title; },
  };
})();
