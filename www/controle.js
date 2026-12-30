// music buttons under the cover: the app itself talks to the player
window.Controls = (() => {
  const box = document.getElementById("controls"), play = document.getElementById("ctl-toggle"); let playing = null;
  for (const b of box.querySelectorAll("button")) b.addEventListener("click", () => App.send("musica", { c: b.dataset.cmd }));
  box.classList.add("on");
  return { setPlaying(p) { if (p !== playing) { playing = p; play.classList.toggle("playing", !!p); } } };
})();
