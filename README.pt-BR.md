# MIDI Drum Mapper

[English](README.md) · **Português (Brasil)**

**Jogue Guitar Hero, Rock Band e outros jogos de ritmo controlados pelo teclado com uma bateria eletrônica no PC.**

O MIDI Drum Mapper é um programa gratuito para Windows que transforma cada batida de uma bateria MIDI em uma tecla. Muitos
jogos permitem tocar a bateria pelo teclado, mas não reconhecem uma bateria MIDI. O programa faz essa ponte: bata nos pads para
conferir, configure o jogo para tocar a bateria pelo teclado e jogue.

**[Baixar a versão mais recente](https://github.com/MatDevBR/MIDI-Drum-Mapper/releases/latest)** ·
[Guia de uso](docs/GUIDE.pt-BR.md) · [Relatar um problema](https://github.com/MatDevBR/MIDI-Drum-Mapper/issues)

![Animação da tela Mapeamento: cada batida acende um pad, mostra a força e acende a lane e a tecla que ela toca; uma batida fraca demais fica vermelha e não é enviada](docs/images/pt-BR/demo.gif)

## Por que não usar um conversor comum de MIDI para teclado?

Pads de bateria não funcionam como teclas de piano. Eles captam a vibração do pad vizinho, quicam e mandam uma mensagem
separada quando a nota termina. O MIDI Drum Mapper foi feito pensando nisso:

- **Uma batida, uma tecla.** A mensagem que o pad manda quando a nota termina nunca aciona uma segunda tecla.
- **Sensibilidade por pad.** Ignore toques leves e vibração em um pad sem mudar os outros.
- **Filtro de batida dupla.** Um pad que quica conta uma vez só.
- **Configure a bateria uma vez.** Todos os perfis de jogo usam a mesma bateria, então um jogo novo só precisa das teclas.
- **Veja o que aconteceu.** A tela mostra cada batida, a tecla que ela virou ou por que foi ignorada.

O programa e o instalador estão disponíveis em português do Brasil e em inglês.

## Funciona com o meu jogo?

O jogo precisa aceitar o teclado para tocar bateria. Fora isso, ele cai em um destes três grupos.

### Testados

Jogados pelo autor no Windows 11, em ports para PC recompilados pela comunidade:

| Jogo | Modo no programa |
|---|---|
| Guitar Hero: Warriors of Rock | Guitar Hero — 5 Lanes |
| Guitar Hero 5 | Guitar Hero — 5 Lanes |
| Guitar Hero: Metallica | Guitar Hero — 5 Lanes |
| Rock Band 2 | Rock Band — 4 Lanes |

O modo **Guitar Hero — 4 Lanes** também foi testado e funciona.

### Podem funcionar, sem teste

- **Ports recompilados de [Guitar Hero: Smash Hits](https://github.com/ElGuslml/GHSmashHRecomp),
  [Guitar Hero: Van Halen](https://github.com/ElGuslml/GHVanHRecomp) e [Band Hero](https://github.com/ElGuslml/BandHRecomp).** Os
  launchers deles também permitem usar o teclado como bateria, mas ainda não foram testados com este programa.
- **Qualquer outro jogo com até cinco lanes de bateria mais o bumbo** que leia a bateria pelo teclado. Escolha o modo com o
  mesmo número de lanes e troque as teclas pelas do jogo.

Testou algum destes? [Conte como foi](https://github.com/MatDevBR/MIDI-Drum-Mapper/issues).

### Não precisam do programa

[YARG](https://github.com/YARC-Official/YARG) e
[Clone Hero](https://wiki.clonehero.net/books/guitars-drums-controllers/page/midi-drums) reconhecem baterias eletrônicas
diretamente.

## Baixar e instalar

Você precisa do Windows 10 (versão 1607 ou mais nova) ou do Windows 11, 64 bits, e de uma bateria eletrônica que se conecte
como dispositivo MIDI, em geral pelo USB. Não precisa instalar mais nada.

Na [página da versão mais recente](https://github.com/MatDevBR/MIDI-Drum-Mapper/releases/latest), abra **Assets** e escolha:

| Arquivo | Escolha se |
|---|---|
| `…-setup-win-x64.exe` (**recomendado**) | Você quer uma instalação normal, com atalho no Menu Iniciar. Instalar só para você não pede administrador. |
| `…-portable-win-x64.zip` | Você prefere extrair uma pasta e abrir o programa, por exemplo de um pen drive. Tudo fica nessa pasta. |

Os arquivos ainda não têm assinatura digital, então o Windows pode mostrar "O Windows protegeu o computador" na primeira
vez. Se você baixou o arquivo da página acima, clique em **Mais informações** e depois em **Executar assim mesmo**. Se preferir,
[confira o download](docs/GUIDE.pt-BR.md#conferir-o-download) antes.

## Primeiros passos

1. **Conecte a bateria.** Ligue-a, abra o programa e bata em qualquer pad. O programa descobre de qual entrada MIDI veio a
   batida.
2. **Escolha o jogo.** Escolha a série e o número de lanes. As teclas já vêm preenchidas; troque as que forem
   diferentes no seu jogo e clique em **Criar e testar pads**.

   <img src="docs/images/pt-BR/setup-game.png" width="560" alt="Escolha o jogo: modos de Guitar Hero e Rock Band e a tecla de cada lane">

3. **Teste os pads.** Aceite as notas sugeridas, se o programa oferecer, e bata em cada pad. A lane ganha um ✓ quando uma
   batida chega nela. Se um pad for para a lane errada, corrija ali mesmo. Depois clique em **Salvar e concluir**.

   ![Teste os pads: quatro de seis lanes testadas, cada uma com um sinal de confirmação](docs/images/pt-BR/setup-test.png)

4. **Configure o jogo para bateria no teclado.** O jogo recebe teclas, não a sua bateria, então ele precisa tratar o teclado
   como bateria. No launcher do jogo, antes de abrir o jogo (os nomes ficam em inglês):
   - Abra **Controls** e selecione **Keyboard and mouse**.
   - Ligue **Play with keyboard and mouse**.
   - Em **Instrument**, escolha **Drums**.
   - No Guitar Hero, escolha em **Drum kit** o número de lanes do passo 2: **5 lanes · Guitar Hero** ou
     **4 lanes · Rock Band**. O Rock Band 2 não tem essa opção.

   ![Animação do launcher do Warriors of Rock: abrir Controls, ligar Play with keyboard and mouse, escolher Drums em Instrument e cinco ou quatro lanes em Drum kit](docs/images/launcher-setup.gif)

   As teclas padrão de bateria do launcher são as mesmas do programa, então em geral não é preciso mudar mais nada. Veja os
   detalhes em [Configurar o jogo](docs/GUIDE.pt-BR.md#configurar-o-jogo).

5. **Jogue.** Aperte **Play** no launcher, clique no jogo e aperte **Ctrl+Shift+F12** para começar a enviar as teclas. Aperte
   de novo para parar.

Da próxima vez, o programa abre direto no último perfil. O [guia de uso](docs/GUIDE.pt-BR.md) explica a disposição dos pads, os
perfis, o ajuste fino e [o que conferir se o jogo não responder](docs/GUIDE.pt-BR.md#solução-de-problemas).

## Bom saber

- **As teclas vão para a janela que estiver na frente.** Por isso a saída sempre começa desligada.
- **O jogo roda como administrador?** Rode o MIDI Drum Mapper como administrador também, senão o Windows bloqueia as teclas.
- **O Windows pode deixar só um programa por vez usar a bateria.** Feche o YARG ou o programa de música se ela aparecer como em
  uso.
- **Alguns jogos ignoram teclas simuladas.** O programa não contorna anti-cheat nem proteção de entrada. Use só onde teclas
  simuladas são permitidas.
- **A bateria funciona offline.** A internet só é usada para procurar versões novas e, se você quiser atualizar, para baixá-las.
  Nenhum dado dos seus perfis, das configurações ou de uso é enviado. Dá para desligar a verificação em `⋯` > **Atualizações…**
  ([detalhes](docs/GUIDE.pt-BR.md#atualizar)).

### Limites atuais

- **Star Power** funciona em Guitar Hero — 5 Lanes batendo nos pratos amarelo e laranja juntos. Também dá para ligar um pad só para
  Star Power ou Overdrive, mas isso ainda não foi testado em um jogo.
- **Rock Band — Pro Drums** aparece no programa, mas ainda não pode ser escolhido.

## Relatos e apoio

Relatos são a forma mais útil de ajudar. [Abra uma issue](https://github.com/MatDevBR/MIDI-Drum-Mapper/issues) para relatar um
problema, sugerir uma ideia ou contar com qual jogo e bateria você testou. Se for um problema, informe a versão do Windows, o
jogo e, se puder, uma [sessão gravada](docs/GUIDE.pt-BR.md#diagnóstico).

O MIDI Drum Mapper é gratuito e nada nele é bloqueado. Se ele for útil para você e quiser apoiar o desenvolvimento, use o
[GitHub Sponsors](https://github.com/sponsors/MatDevBR).

## Compilar o código

Você precisa do Windows e do [SDK do .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build MidiDrumMapper.sln -c Release
dotnet test MidiDrumMapper.sln
dotnet publish src/MidiDrumMapper -p:PublishProfile=win-x64   # cria publish\MidiDrumMapper.exe
```

O guia explica a [linha de comando](docs/GUIDE.pt-BR.md#linha-de-comando) e como
[gerar os pacotes da release](docs/GUIDE.pt-BR.md#gerar-os-pacotes-da-release). As [notas técnicas](docs/DESIGN.md) mostram como
ele funciona por dentro.

## Licença e créditos

Publicado sob a [licença MIT](LICENSE). Usa o [NAudio](https://github.com/naudio/NAudio) (MIT) para ler MIDI. O filtro de
batidas segue o comportamento do [YARG](https://github.com/YARC-Official/YARG) (LGPL-3.0), estudado só para isso; nenhum código
do YARG está incluído.

Guitar Hero e Rock Band são marcas dos seus respectivos donos. Este projeto não tem ligação com eles nem o apoio deles.
