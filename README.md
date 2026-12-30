<p align="center"><img src="docs/banner.svg" alt="Miku Lyrics" width="100%"></p>

<p align="center">
A letra da música que está tocando no seu PC, acesa palavra por palavra e pulando na batida.<br>
App para Windows, em janela ou como papel de parede. Feito por <b>Vicente Pilonetto</b>.
</p>

<p align="center">
<a href="https://github.com/Vicente-PIlonetto/Miku-Lyrics/releases/latest"><b>Baixar para Windows</b></a>
</p>

<p align="center"><img src="docs/tela-tudo.png" alt="Capa, letra e barras do som sobre o fundo vivo" width="92%"></p>

<p align="center"><img src="docs/divisoria.svg" alt="" width="100%"></p>

## O que ele faz

<table>
<tr>
<td width="33%" valign="top"><img src="docs/letra.svg" alt="" width="100%"><br><b>Letra na hora certa</b><br>Busca a letra em <a href="https://lrclib.net">lrclib.net</a> e acende a palavra cantada. Continua certa quando o som sai pelo celular.</td>
<td width="33%" valign="top"><img src="docs/barras.svg" alt="" width="100%"><br><b>Barras do som</b><br>Do grave, à esquerda, ao agudo, à direita. A cor vem da capa do álbum.</td>
<td width="33%" valign="top"><img src="docs/fundo.svg" alt="" width="100%"><br><b>Fundo vivo</b><br>Na qualidade máxima, as cores da capa se movem atrás da letra.</td>
</tr>
<tr>
<td valign="top"><img src="docs/janelas.svg" alt="" width="100%"><br><b>Janelas separadas</b><br>Capa em uma, letra em outra. Cada uma tem sua tela cheia sem bordas.</td>
<td valign="top"><img src="docs/danca.svg" alt="" width="100%"><br><b>Dança na batida</b><br>Garotas dançando junto da letra ou soltas pela tela, sem fundo. Os vídeos não vêm aqui, <a href="#os-vídeos-das-danças">veja como usar os seus</a>.</td>
<td valign="top"><img src="docs/fixa.svg" alt="" width="100%"><br><b>Por cima de tudo</b><br>Fixe a janela sobre os outros apps, sem borda e com a transparência que quiser.</td>
</tr>
</table>

As opções ficam no botão direito do mouse ou no ícone ao lado do relógio. F11 abre a tela cheia.

## Do jeito que você preferir

<table>
<tr>
<td width="50%"><img src="docs/tela-letra.png" alt="Só a letra, inclinando com a batida"><br>Só a letra, solta na batida</td>
<td width="50%"><img src="docs/tela-fixa.png" alt="Só a letra, parada no lugar"><br>Letra fixa, parada no lugar</td>
</tr>
</table>

<p align="center"><img src="docs/tela-capa.png" alt="Só a capa, com os botões da música" width="58%"><br>Só a capa, com os botões da música</p>

São quatro níveis de qualidade, do leve, para PCs mais fracos, ao máximo.

<sub>A música, a capa e a letra dos prints foram inventadas para esta página.</sub>

<p align="center"><img src="docs/divisoria.svg" alt="" width="100%"></p>

## Instalar

1. Baixe o instalador na [última versão](https://github.com/Vicente-PIlonetto/Miku-Lyrics/releases/latest).
2. Abra e siga os passos. Funciona no Windows 10 (1809) ou mais novo, 64 bits.
3. Toque uma música no Spotify, no navegador ou em outro player.

O instalador não tem assinatura digital, então o Windows pode mostrar um aviso na primeira vez.

## Os vídeos das danças

Os vídeos e o ícone da versão com dança são de outros autores e não estão neste repositório nem no instalador público. Sem eles, todo o resto funciona.

Para usar os seus, coloque em `www/`:

| Arquivo | Uso |
|---|---|
| `dancer-alta.webm`, `dancer-media.webm`, `dancer-leve.webm` | A dança em cada qualidade |
| `dancer-solo.webm` | A garota sem moldura, para a janela solta (opcional) |

Cada quadro tem a imagem na metade de cima e a máscara de transparência na de baixo. Os tempos de cada pose ficam em `POSES`, no começo de `www/dance.js`.

## Compilar

Precisa de [.NET SDK](https://dotnet.microsoft.com/download) e Git Bash.

```bash
bash codigo/compilar.sh
```

Isso cria o `MikuLyrics.exe` na pasta principal. Para gerar o instalador, instale o [Inno Setup 6](https://jrsoftware.org/isinfo.php) e abra o `codigo/instalador.iss` nele.

| Pasta | Conteúdo |
|---|---|
| `codigo/App.cs` | Janelas, papel de parede, menu e ajustes |
| `codigo/Som.cs` | Captura do som do PC e as 64 faixas das barras |
| `codigo/Musica.cs` | Música atual do Windows e os botões |
| `www/` | A tela: letras, dança, capa e fundo |

## Créditos

- Tela e letras feitas a partir de [Live Lyrics for Wallpaper Engine](https://github.com/am1dreaming/Live-Lyrics-for-Wallpaper-Engine), de am1dreaming (MIT)
- Exibição: Microsoft Edge WebView2 (licença em `codigo/webview2/LICENSE.txt`)
- Hatsune Miku é uma personagem da [Crypton Future Media](https://piapro.net/intl/en.html). As artes desta página e o ícone foram feitos com IA (Gemini).
- As outras personagens também pertencem aos seus donos. Este projeto é de fã e não tem ligação com eles, nem com o Spotify ou o Wallpaper Engine.

Código sob a licença [MIT](LICENSE).
