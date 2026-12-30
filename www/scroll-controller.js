// MinenkoY
window.ScrollController = (function () {
  "use strict";

  let viewport = null, content = null, spring = null;
  let anchor = 0;
  let lastEl = null;
  let lastApplied = null;
  let paged = false;

  const FREQUENCY = 2.5;
  const DAMPING = 1.0;

  function init(viewportEl, contentEl) {
    viewport = viewportEl;
    content = contentEl;
    spring = new Spring(FREQUENCY, DAMPING, 0);
    apply();
  }

  function setActiveLine(el, snap) {
    if (!el || !viewport || !spring) return;
    lastEl = el;
    if (paged) { turnPage(el, false); return; }
    const vpRect = viewport.getBoundingClientRect();
    const elRect = el.getBoundingClientRect();
    const elCenter = elRect.top - vpRect.top + elRect.height / 2;
    const delta = elCenter - (viewport.clientHeight / 2 + anchor);
    const target = spring.position + delta;
    spring.setGoal(target);
    if (snap) { spring.reset(target); apply(); }
  }

  // Fixed lyrics: the text stays where it is until the line being sung would leave the screen,
  // then the next page starts with that line on top.
  function turnPage(el, force) {
    const vp = viewport.getBoundingClientRect(), r = el.getBoundingClientRect();
    const margin = Math.min(70, vp.height * 0.15), top = r.top - vp.top;
    if (!force && top >= margin - 2 && top + r.height <= vp.height - margin) return;
    spring.reset(spring.position + top - margin); apply();
    content.animate([{ opacity: 0 }, { opacity: 1 }], 250);
  }
  function setPaged(on) {
    if (on === paged) return;
    paged = on;
    if (!lastEl || !lastEl.isConnected) return;
    if (paged) turnPage(lastEl, true); else setActiveLine(lastEl, true);
  }

  function setAnchorPercent(pct) {
    if (!viewport) { anchor = 0; return; }
    anchor = viewport.clientHeight * (pct / 100);
    if (lastEl) setActiveLine(lastEl, false);
  }

  function step(dt) {
    if (!spring) return;
    spring.Step(dt);
    apply();
  }

  function apply() {
    if (!content) return;
    const v = (-spring.position).toFixed(2);
    if (v === lastApplied) return;
    lastApplied = v;
    content.style.transform = `translate3d(0, ${v}px, 0)`;
  }

  return { init, setActiveLine, setAnchorPercent, setPaged, step };
})();
