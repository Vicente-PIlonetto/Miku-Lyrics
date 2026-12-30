// MinenkoY
(function () {
  const coverSvg = `
    <svg xmlns="http://www.w3.org/2000/svg" width="640" height="640" viewBox="0 0 640 640">
      <defs>
        <linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0%"  stop-color="#c9384f"/>
          <stop offset="55%" stop-color="#5b1b3a"/>
          <stop offset="100%" stop-color="#140a1f"/>
        </linearGradient>
      </defs>
      <rect width="640" height="640" fill="url(#g)"/>
      <circle cx="470" cy="170" r="170" fill="#ffffff" opacity="0.05"/>
      <circle cx="150" cy="500" r="130" fill="#ff9bb0" opacity="0.10"/>
      <text x="50%" y="52%" font-family="Segoe UI, sans-serif" font-size="150"
            font-weight="800" fill="#ffffff" opacity="0.9"
            text-anchor="middle" dominant-baseline="middle">ML</text>
    </svg>`;
  const coverUrl =
    "data:image/svg+xml;charset=utf-8," + encodeURIComponent(coverSvg.trim());

  const raw = [
    [1.2,  "Toque uma música no Spotify"],
    [4.6,  "no YouTube ou em outro app"],
    [8.0,  "e a letra aparece aqui"],
    [11.4, "no tempo certo da música"],
    [14.9, "As garotas dançam na batida"],
    [18.3, "as barras seguem o som"],
    [21.8, "e as cores vêm da capa"],
    [25.2, "Botão direito abre as opções"],
    [28.7, "(dá para mudar tudo)", true],
    [31.6, "Só a letra, se você quiser"],
    [35.0, "ou só a capa do álbum"],
    [38.5, "Fixe por cima dos seus apps"],
    [42.4, "ou use de papel de parede"],
    [46.0, "Agora é com você"],
    [49.5, "escolha uma música"],
    [53.0, "e aumente o volume"],
  ];

  const LOOP_MS = 57000;

  const lines = raw.map((r, i) => {
    const startMs = Math.round(r[0] * 1000);
    const endMs = i < raw.length - 1
      ? Math.round(raw[i + 1][0] * 1000)
      : LOOP_MS;
    return {
      startMs,
      endMs,
      text: r[1],
      isBackground: !!r[2],
      words: [],
    };
  });

  window.MOCK_DATA = {
    __loopMs: LOOP_MS,
    track: {
      title: "Miku Lyrics",
      artist: "Nenhuma música tocando",
      coverUrl,
      durationMs: LOOP_MS,
    },
    position: 0,
    isPlaying: true,
    timestamp: Date.now(),
    lyrics: {
      type: "line",
      lines,
    },
  };
})();
