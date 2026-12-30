# Miku Lyrics

App para Windows que mostra a letra da música que está tocando, com dançarinas e barras no ritmo da batida. Funciona em janela ou como papel de parede.

Desenvolvido por **Vicente Pilonetto**.

## O que ele faz

- Letra em tempo real, com a palavra cantada acesa (letras de [lrclib.net](https://lrclib.net))
- Mostra tudo, só a letra ou só a capa do álbum
- Capa e letra em duas janelas separadas, cada uma com sua tela cheia sem bordas
- Letra animada na batida ou fixa, parada no lugar
- Miku, Ellen, Kiana e Rina dançando na batida: ligue e desligue cada uma, ou todas de uma vez
- Barras do som, do grave ao agudo, na cor da capa
- Botões de voltar, pausar e avançar
- Janela fixa por cima dos apps, sem borda, transparente ou em tela cheia (F11)
- Quatro níveis de qualidade, do leve para PCs mais fracos ao máximo, com o fundo vivo feito das cores da capa

As opções ficam no botão direito do mouse ou no ícone ao lado do relógio.

## O que não vem neste repositório

Os vídeos das danças e o ícone são de outros autores e não estão aqui. Sem eles o app funciona normalmente, só que sem as garotas.

Para usar as suas, coloque em `www/` os arquivos `dancer-alta.webm`, `dancer-media.webm` e `dancer-leve.webm`. Cada quadro tem a imagem na metade de cima e a máscara de transparência na metade de baixo. Os tempos de cada pose ficam em `POSES`, no começo de `www/dance.js`.

## Como compilar

Precisa de Windows 10 (1809) ou mais novo, 64 bits, [.NET SDK](https://dotnet.microsoft.com/download) e Git Bash.

```bash
bash codigo/compilar.sh
```

Isso cria o `MikuLyrics.exe` na pasta principal. Para gerar o instalador, instale também o [Inno Setup 6](https://jrsoftware.org/isinfo.php) e abra o `codigo/instalador.iss` nele.

## Pastas

| Pasta | Conteúdo |
|---|---|
| `codigo/App.cs` | Janela, papel de parede, menu e ajustes |
| `codigo/Som.cs` | Captura do som do PC e as 64 faixas das barras |
| `codigo/Musica.cs` | Música atual do Windows e os botões |
| `www/` | A tela: letras, dança, capa e fundo |

## Créditos

- Tela e letras feitas a partir de [Live Lyrics for Wallpaper Engine](https://github.com/am1dreaming/Live-Lyrics-for-Wallpaper-Engine), de am1dreaming (MIT)
- Exibição: Microsoft Edge WebView2 (licença em `codigo/webview2/LICENSE.txt`)
- Miku, Ellen, Kiana e Rina pertencem aos seus donos. Este projeto é de fã e não tem ligação com eles, nem com o Spotify ou o Wallpaper Engine.

## Licença

MIT, veja [LICENSE](LICENSE).
