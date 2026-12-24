# MIDI Drum Mapper

Toque com a sua bateria eletrônica MIDI jogos de ritmo que só aceitam teclado. Cada batida num pad vira um toque curto
de tecla no jogo, com filtro de força e de batida dupla por pad, como o do YARG. Só Windows.

Jogos testados no PC: **Guitar Hero: Warriors of Rock**, **Guitar Hero 5**, **Guitar Hero: Metallica** (5 lanes) e
**Rock Band 2** (4 lanes).

![Tela Mapeamento: a bateria, o sinal da última batida e as lanes do jogo com as teclas](docs/images/mapping.png)

## O que ele resolve

| Problema dos conversores MIDI → teclado comuns | Aqui |
|---|---|
| Cada batida manda "apertou" e "soltou", e os dois viram tecla | Só a batida aperta a tecla; o "soltou" é ignorado |
| Batidas fracas e a vibração de um pad vizinho disparam notas | Força mínima por pad |
| O pad quica e dispara duas vezes | Debounce por pad e o bloqueio de 5 ms por lane do YARG |
| Batidas rápidas se perdem | Nenhuma espera no caminho do MIDI; cada tecla é solta pelo seu próprio timer |
| Não dá para ajustar quanto tempo a tecla fica apertada | **Hold** por perfil, ajustável com o jogo rodando |
| Configurar do zero para cada jogo | A bateria é configurada uma vez e usada por todos os perfis de jogo |

## Baixar

Em [Releases](https://github.com/MatDevBR/MIDI-Drum-Mapper/releases) há duas opções. As duas trazem o mesmo programa
e não precisam do .NET nem de mais nada instalado.

| Arquivo | Para quem |
|---|---|
| `MIDI-Drum-Mapper-<versão>-setup-win-x64.exe` (**recomendado**) | Instala, cria atalho no Menu Iniciar e aparece em Aplicativos instalados. Não pede administrador. |
| `MIDI-Drum-Mapper-<versão>-portable-win-x64.zip` | Extraia e abra `MidiDrumMapper.exe`. Tudo fica na própria pasta; bom para pen drive. |

- Windows 10 (1607 ou mais novo) ou 11, 64 bits. Testado no Windows 11.
- Os arquivos não são assinados. Na primeira vez o Windows pode mostrar "O Windows protegeu o computador": clique em
  **Mais informações** → **Executar assim mesmo**. Para conferir o download, compare com o `SHA256SUMS.txt` da release
  (`Get-FileHash <arquivo>` no PowerShell).

**Atualizar.** Instalador: rode o novo por cima; ele fecha o programa se estiver aberto e mantém seus perfis.
Portátil: extraia a versão nova e copie para ela a pasta `Data\` da antiga.

**Desinstalar.** Pelo Windows, em Aplicativos instalados. Perfis, bateria e sessões ficam em Documentos; apague a pasta
`Documentos\MIDI Drum Mapper\` se não quiser mais. A versão portátil é só apagar a pasta.

**Idioma.** Português do Brasil ou inglês. O instalador pergunta logo no começo, e o programa abre no idioma
escolhido. A versão portátil começa no idioma do Windows. Para trocar depois: menu `⋯` ao lado do perfil,
**Language / Idioma**; vale na próxima vez que o programa abrir. Este guia usa os nomes em português.

## Primeiro uso

Na primeira vez o programa abre uma configuração de três passos.

**1. Bateria.** Ligue a bateria no USB e bata em qualquer pad. A entrada que recebeu a batida é escolhida, com o canal
dela. Se a bateria não aparece, a tela mostra o que conferir. Também dá para importar a configuração de bateria do
YARG (`Importar do YARG…`) ou conectar a bateria depois.

![Passo 1: as entradas MIDI, a que recebeu a batida está escolhida](docs/images/setup-kit.png)

**2. Jogo.** Escolha a série do jogo e o número de lanes que aparece na tela dele. As teclas já vêm prontas:

| Modo | Vermelho | Amarelo | Azul | Laranja | Verde | Bumbo | Especial |
|---|---|---|---|---|---|---|---|
| Guitar Hero — 5 Lanes | D | F | J | K | L | Espaço | Star Power: Backspace |
| Guitar Hero — 4 Lanes | D | F | J | | K | Espaço | Star Power: Backspace |
| Rock Band — 4 Lanes | D | F | J | | K | Espaço | Overdrive: Backspace |

Se o seu jogo usa outras teclas, clique na caixa e aperte a tecla nova; **Restaurar padrão** volta às do modo.
**Rock Band — Pro Drums** (pratos separados dos tambores) aparece na tela, mas ainda não pode ser escolhido.

![Passo 2: os modos por série de jogo e as teclas de cada lane](docs/images/setup-game.png)

**3. Testar pads.** Abre a tela principal. Se faltam notas, **Aceitar … sugestões** liga cada lane de uma vez: com as notas que
a sua bateria já tem configuradas (`DA SUA BATERIA`) ou, sem elas, com as notas padrão (`SUGESTÃO GM`). Confira batendo,
porque cada bateria tem suas notas. Bata em cada pad: a lane ganha um ✓ quando uma
batida chega nela. A saída fica desligada durante o teste. Termine com **Salvar e concluir**; **Concluir depois** deixa o teste
para a próxima vez.

![Passo 3: progresso do teste, com as lanes testadas marcadas](docs/images/setup-test.png)

**Jogar.** Abra o jogo e clique nele. Aperte **Ctrl+Shift+F12** para ligar a saída (aperte de novo para desligar). O
atalho funciona de dentro do jogo. As teclas vão para a janela em foco. Das próximas vezes o programa abre direto no
último perfil.

## Qual pad toca em qual lane

A disposição sugerida, que você pode mudar à vontade em Mapeamento:

| Pad | Guitar Hero — 5 Lanes | 4 Lanes (Guitar Hero e Rock Band) |
|---|---|---|
| Caixa | Vermelho | Vermelho |
| Chimbal | Amarelo | Amarelo |
| Tom 1 | Azul | Amarelo |
| Tom 2 | Azul | Azul |
| Condução (ride) | Laranja | Azul |
| Ataque (crash) | Laranja | Verde |
| Surdo | Verde | Verde |
| Bumbo | Bumbo | Bumbo |

**Star Power / Overdrive** é opcional: a tecla já vem pronta, mas nenhum pad é ligado sozinho. Para usar, vá até a última
linha de Mapeamento, aperte **+** e bata no pad ou pedal escolhido. Se ele já toca outra lane, o programa pergunta se deve
trocar (**Mover**) ou tocar as duas (**Ligar também**).

## Perfis e bateria

- A **bateria** guarda o que é físico: a entrada MIDI, o canal e, por pad, as notas, a força mínima e o debounce.
- O **perfil** guarda o que é do jogo: o modo, a tecla de cada lane e o hold. Vários perfis usam a mesma bateria.
- As notas de 5 lanes e de 4 lanes são separadas: ajustar um perfil de 4 lanes não mexe no de 5, e vice-versa. O bumbo, os
  pads, a entrada MIDI e o canal valem para todos. Quando uma mudança também vale para outros perfis, a tela diz quais
  (`também em …`).
- Para trocar o modo de um jogo, crie outro perfil com **Novo perfil…**; a bateria é a mesma.
- Pelo menu `⋯` ao lado do perfil: **Novo perfil…** (outro jogo, mesma bateria), **Nova bateria…**, **Duplicar…**,
  **Renomear…**, **Abrir…** e **Language / Idioma**. Nenhum arquivo existente é sobrescrito.
- Os arquivos ficam em `Documentos\MIDI Drum Mapper\` (`drums\`, `profiles\`, `sessions\`). Se a pasta Documentos não
  aceitar gravação, eles ficam em `%LocalAppData%\MidiDrumMapper\`, com um aviso.
- Na versão portátil, tudo (inclusive o último perfil aberto) fica em `Data\`, ao lado do exe; nada vai para
  Documentos. Apagar o `portable.txt` da pasta faz o programa usar Documentos, como a versão instalada.

## A tela

- O ícone **ⓘ** ao lado de um ajuste explica o que ele faz e quando aumentar ou diminuir. Passe o mouse, clique ou use Tab.
- **SAÍDA DESLIGADA / LIGADA**: as teclas só são enviadas com a saída ligada. Ela sempre começa desligada; desligar solta todas
  as teclas.
- **Hold − / +**: quanto tempo cada tecla fica apertada.
- **Mapeamento**: a bateria desenhada acende a cada batida; a faixa **SINAL** mostra a última batida (nota → pad →
  resultado → tecla) e, à direita, a pista do jogo com as teclas. Cada linha é uma nota: força da última batida, **Força
  mínima**, **Debounce**, **Trocar** (troca a nota batendo no pad) e a lane com a tecla.
- **Monitor**: as últimas 500 mensagens MIDI e o que aconteceu com cada uma (`BATIDA → F`, `fraca`, `debounce`,
  `soltou`).

  ![Monitor](docs/images/monitor.png)

- **Diagnóstico**: contadores de batidas, descartes e falhas de envio, latência entre a batida e a tecla, log e
  **Gravar sessão**, que grava cada mensagem num CSV em `sessions\`. Útil para mostrar um problema que aconteceu
  jogando.

  ![Diagnóstico](docs/images/diagnostics.png)

- **♡ Apoiar o projeto**: mostra como apoiar o projeto pelo [GitHub Sponsors](https://github.com/sponsors/MatDevBR), se você
  quiser. O programa é gratuito e completo com ou sem contribuição, e essa janela nunca abre sozinha.

## Compatibilidade

| Jogo | Modo | Situação |
|---|---|---|
| Guitar Hero: Warriors of Rock, Guitar Hero 5 e Guitar Hero: Metallica | Guitar Hero — 5 Lanes | Testados pelo autor, com o mesmo perfil |
| Rock Band 2 | Rock Band — 4 Lanes | Testado pelo autor |
| Jogos Guitar Hero com bateria de 4 lanes | Guitar Hero — 4 Lanes | Teclas documentadas no port, não testado |
| Outros ports de PC do Guitar Hero (World Tour, Smash Hits, Van Halen) | Guitar Hero — 5 Lanes ou 4 Lanes | Possível, não testado ([fonte](https://heldgames.com/guides/guitar-hero-recompiled-pc-ports)) |
| Rock Band 3 pelo RPCS3 (teclado mapeado na bateria emulada) | Rock Band — 4 Lanes | Possível, não testado ([fonte](https://forums.rpcs3.net/showthread.php?pid=317154)) |

Star Power e Overdrive por um pad da bateria ainda não foram testados dentro de um jogo.

"Possível" quer dizer que o jogo tem bateria e aceita teclado segundo a fonte, não que foi testado com este programa.
**YARG** e **Clone Hero** leem bateria MIDI diretamente ([Clone Hero](https://wiki.clonehero.net/books/guitars-drums-controllers/page/midi-drums)):
neles você não precisa deste programa.

## Dicas de ajuste

- **Hold** precisa durar pelo menos um quadro do jogo, senão o jogo pode não ver a tecla: 17 ms a 60 FPS, 7 ms a
  144 FPS. Deixe menor ou igual ao debounce para duas batidas no mesmo pad não se sobreporem. Comece com 25 ms.
- **Força mínima**: notas novas começam em 20. Se um pad dispara quando você bate no vizinho, suba o valor; se uma
  batida leve não conta, desça. A barra de cada linha mostra a força da última batida e a marca do mínimo.
- **Debounce**: notas novas começam em 25 ms. Se um pad às vezes conta duas vezes, suba.
- Importando do YARG, os valores são os do YARG. O YARG guarda a força mínima como fração (`0,2834646` = 36/127) e
  compara em precisão simples, então esse valor pede força **37**. O programa faz igual: o que conta no YARG conta aqui.

## Limites e avisos

- Nem todo jogo aceita teclado simulado. Funcionar no Bloco de Notas não garante que funciona no jogo.
- Se o jogo roda como administrador, rode o MIDI Drum Mapper como administrador também: o Windows bloqueia teclas
  vindas de um programa com menos permissão. O Diagnóstico mostra isso em **Falhas de envio**.
- As teclas vão para a janela em foco, qualquer que seja.
- O Windows deixa cada entrada MIDI com um programa só. Feche o YARG ou uma DAW que esteja usando a bateria.
- Se outro programa já usa **Ctrl+Shift+F12**, ligue a saída pelo botão **SAÍDA DESLIGADA** antes de clicar no jogo.
- O programa não contorna anti-cheat nem proteção de entrada. Use onde teclado simulado é permitido.
- A latência medida é só a do programa. USB, módulo da bateria e o próprio jogo somam mais.
- Se o processo for morto pelo Gerenciador de Tarefas, uma tecla pode ficar presa até você apertá-la uma vez.

## Avançado

### Compilar e testar

Precisa do [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build MidiDrumMapper.sln -c Release
dotnet test MidiDrumMapper.sln
dotnet publish src/MidiDrumMapper -p:PublishProfile=win-x64   # cria publish\MidiDrumMapper.exe
```

Para gerar os pacotes da release (instalador, ZIP portátil e `SHA256SUMS.txt` em `artifacts\`), com o
[Inno Setup 7](https://jrsoftware.org/isinfo.php) instalado (`winget install --id JRSoftware.InnoSetup.7 -e`):

```powershell
powershell -ExecutionPolicy Bypass -File build\release.ps1
```

A versão vem só do `<Version>` em `src/MidiDrumMapper/MidiDrumMapper.csproj`. O script roda os testes antes e para se
algum falhar.

Os testes usam o arquivo real `Bateria's MidiDevice Bindings #2.yargbinds` da raiz e conferem que ele nunca é
alterado.

### Linha de comando

```powershell
# Listar as entradas MIDI
MidiDrumMapper.exe --list

# Criar a bateria a partir do export do YARG (nunca sobrescreve um arquivo existente)
MidiDrumMapper.exe --import "Bateria's MidiDevice Bindings #2.yargbinds" --out drums/ddrum.json --device DDRUM --channel 10

# Abrir um perfil específico; --dry-run não envia nada e já começa ligado para mostrar cada resultado
MidiDrumMapper.exe --profile profiles/ghwor-5lane.json --dry-run
```

- `--console`: usa o terminal em vez da janela (Enter liga/desliga a saída, V log por batida, S estatísticas,
  `+`/`-` hold, Q sai).
- `--monitor --device DDRUM`: só mostra as mensagens MIDI cruas.
- `--record ARQUIVO.csv`: começa a gravar a sessão já ao abrir. O CSV traz uma linha por mensagem
  (`time_ms,channel,type,note,velocity,actions,results,keys,output`) e pode ser reproduzido nos testes
  (`SessionRecord.ReadNotes`).
- Do código-fonte, troque `MidiDrumMapper.exe` por `dotnet run --project src/MidiDrumMapper -c Release --`.

Detalhes técnicos: [docs/DESIGN.md](docs/DESIGN.md).

## Licença

MIT (ver `LICENSE`). Usa [NAudio](https://github.com/naudio/NAudio) (MIT). O YARG (LGPL-3.0) foi estudado só pelo
comportamento; nenhum código do YARG está incluído.
