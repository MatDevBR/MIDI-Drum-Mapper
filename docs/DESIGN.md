# Design

## Stack

| Escolha | Motivo |
|---|---|
| C# / .NET 8 | Nativo no Windows, inicia rápido, P/Invoke simples. É o SDK instalado na máquina de desenvolvimento |
| NAudio.Midi **2.2.1** | Entrada MIDI winmm pequena e madura. A 3.x exige .NET 9; a 2.2.1 é netstandard2.0 |
| `SendInput` com `KEYEVENTF_SCANCODE` | Jogos que leem o teclado por raw input/DirectInput enxergam scan codes. Alguns ignoram entradas só com virtual key |
| `timeBeginPeriod(1)` durante a execução | A resolução padrão do timer é 15,6 ms, o que transformaria uma tecla de 25 ms em ~31 ms |
| System.Text.Json, xUnit | Nativos do .NET / padrão |
| WPF sem XAML, uma tela só | Tela mínima de mapeamento e teste, no estilo do YARG. A interface definitiva (XAML, editor completo, localização) fica para a Fase 4 |
| Publicação self-contained, arquivo único (`win-x64.pubxml`) | `publish\MidiDrumMapper.exe` abre com duplo clique sem .NET instalado (~70 MB). Sem instalador por enquanto |

**Inicialização sem argumentos** (duplo clique): o processo continua sendo `Exe` (console), para que `--list`,
`--monitor`, `--import` e `--console` funcionem no terminal; se o console pertence só a ele (duplo clique),
`FreeConsole` o fecha. Abre o último perfil (`%LocalAppData%\MidiDrumMapper\settings.json`) ou pergunta qual
abrir. Cada perfil ganha uma janela (`ShowDialog` numa thread STA, pois só pode existir um `Application` por
processo); trocar de perfil fecha a janela, descarta a sessão (teclas soltas, atalho liberado) e abre a próxima.
Os brushes estáticos são congelados porque janelas de threads diferentes os compartilham. Erros de perfil aparecem
numa `MessageBox` em vez de derrubar o processo em silêncio.

Sem servidores, nuvem, IA ou rede. Tudo funciona offline.

## Projetos

```
src/MidiDrumMapper.Core   net8.0, sem código Windows, sem dependências. Totalmente coberto por testes.
  YargBindsImporter       .yargbinds v4 -> ações (Elite / FourLane / FiveLane + Kick compartilhado)
  DrumProcessor           eventos de nota -> batidas, com a semântica do YARG
  KeyScheduler            pulsos de tecla: pressionar, prazo de liberação, regra de conflito
  DrumKit                 perfil físico da bateria (JSON próprio): dispositivo, canal, notas e filtros dos 3 grupos
  Profile                 perfil de jogo: kit usado, grupo, teclas, duração da tecla
  Stats                   contadores, latência
  SessionRecord           formato CSV das sessões gravadas (--record) e leitura para replay
src/MidiDrumMapper        app net8.0-windows (console + WPF no mesmo executável)
  Session                 uma execução: kit + perfil, entrada MIDI, saída de teclas, gravação
  MappingWindow           janela: barra do topo, menu lateral, cartões de mapeamento estilo YARG (WPF sem XAML)
  DrumKitView             desenho da bateria (notas General MIDI), acende a cada golpe
  MonitorView             MIDI Monitor: últimas 500 mensagens e o resultado de cada uma
  DiagnosticsView         contadores, latência, log, gravação de sessão
  Theme                   cores e fábricas de controles compartilhadas
  MidiSource              MidiIn do NAudio, reconexão pelo nome, filtro de canal
  KeyOutput               thread de saída + SendInput
  Hotkey                  atalho global Ctrl+Shift+F12
  Program                 linha de comando, modo terminal, início sem argumentos
  AppSettings             último perfil aberto
tests/MidiDrumMapper.Tests  referencia só o Core
```

## Perfis

- **Kit da bateria** (`drums/ddrum.json`): criado uma vez com `--import` a partir do `.yargbinds` (que nunca é
  alterado) e depois editado pela tela. Guarda dispositivo, canal e, para cada ação dos três grupos mais o bumbo
  compartilhado, as notas com `minVelocity`, `debounceMs` e `mode`. `yargPressPoint` guarda o valor original do YARG
  até o threshold ser alterado. Salvo de forma atômica (arquivo temporário e troca), então uma queda no meio da
  gravação não corrompe o arquivo.
- **Perfil de jogo** (`profiles/*.json`): caminho do kit, grupo (`FiveLane`, `FourLane`, `Elite`), `holdMs` e
  teclas por ação. A tela reescreve o arquivo ao salvar (comentários não são mantidos).
- O threshold é guardado como **velocity mínima inteira** (1-127). Para velocities inteiras,
  `v/127f >= PressPoint` equivale a `v >= MinVelocity`, então o comportamento é idêntico ao do YARG e sem
  ambiguidade de arredondamento.

## Fluxo de dados e threads

```
thread de callback winmm          thread de saída (Highest)            thread da tela (ou do console)
msg MIDI -> filtro de canal ->    fila -> KeyScheduler -> SendInput     a cada 16 ms: eventos para a tela, log,
DrumProcessor -> Hit -> fila             liberações no prazo            verificação do dispositivo (1 s), gravação
          \-> fila de eventos da tela (só com a tela aberta)
```

- A thread MIDI nunca dorme nem bloqueia: só roda o processador e enfileira. Ela nunca chama a tela diretamente.
- Os tempos são ticks do `Stopwatch` tirados na entrada do callback (monotônicos, resolução abaixo de 1 µs).
- Cada edição na tela monta um processador novo e o troca de uma vez (campo `volatile`); a thread MIDI lê a
  referência uma vez por mensagem. Os timers de debounce recomeçam após uma edição. Ao desconectar o dispositivo,
  as teclas são soltas e o processador é recriado.
- A gravação só enfileira linhas na thread MIDI; a escrita em disco é feita pela thread da tela/console.

## Semântica do YARG reproduzida (YARG `dev`, analisado em 2026-12-19)

Arquivos-fonte: `Reusable/ReusableSingleButtonBinding.cs`, `Runtime/RuntimeSingleButtonBinding.cs`,
`Runtime/RuntimeButtonBinding.cs` (`RuntimeImpulseBinding`), `DebounceTimer.cs`, `Serialization/BindingSerialization.v4.cs`,
`Templates/ReusableBindingSetTemplates.*DrumKit.cs`, e no Minis (`polson/Minis#yarg`) `MidiButtonControl.cs`, `MidiPort.cs`.

**Valor de uma nota**: `velocity / 127f` (float). NoteOff e NoteOn com velocity 0 valem 0.

**Pressionado**: `valor >= PressPoint`, comparado em float. Consequências para o arquivo real:

| Press point no arquivo | Velocity mínima |
|---|---|
| `0,007874016` (bumbo) | 1 |
| `0,2755905` | 35 |
| `0,2756` | 36 |
| `0,2834646` | **37** |

**Valores padrão quando um parâmetro é omitido**

| Parâmetro | Padrão | Origem |
|---|---|---|
| `DebounceThreshold` do controle | 5 ms | `ReusableSingleButtonBinding.DEBOUNCE_THRESHOLD_DEFAULT` |
| `DebounceMode` do controle | `Press` | `DEBOUNCE_MODE_DEFAULT` |
| `PressPoint` do controle | 1/127 | Minis `MidiButtonControl.pressPoint` (não a constante 0,5: o YARG usa o press point do próprio controle) |
| `Inverted` do controle | false | (sem sentido para notas; gera aviso e é ignorado) |
| `DebounceThreshold` da ação | 5 ms | `ReusableButtonBinding.DEBOUNCE_THRESHOLD_DEFAULT` |

**Formato dos números**: o YARG grava e lê os parâmetros com a cultura atual do Windows, por isso `0,2755905` num
Windows pt-BR. O importador aceita vírgula ou ponto, seja qual for a cultura da máquina, e mantém o mesmo valor float
que o YARG usa.

**Debounce do controle, modo Press** (`RuntimeSingleButtonBinding`): uma batida arma um timer. Até ele expirar, o
estado do controle continua pressionado; valores recebidos nesse intervalo só substituem um valor pendente. Quando o
timer expira, o estado passa a ser o valor pendente. Uma batida é a passagem de não pressionado para pressionado. O
YARG resolve a expiração a cada frame; o mapper resolve no próximo evento daquele controle, usando o valor que estava
pendente na expiração. No modo Press o timer só corre enquanto o controle está pressionado, então a expiração nunca
gera uma batida: a resolução tardia produz as mesmas batidas.

**Trava da lane** (`RuntimeImpulseBinding`): as ações de bateria são bindings do tipo impulse. Cada batida de um
controle dispara a lane, a menos que a lane tenha disparado há menos que o debounce da ação (5 ms). Exemplo: 46 e 44
na lane amarela em menos de 5 ms → uma batida. O segundo timer do YARG, o do estado coletivo, na prática arma nos
mesmos instantes e não foi modelado.

**Ainda não suportado**: os modos `Release` e `PressAndRelease` precisam de expiração por timer (podem gerar uma
batida na expiração). Eles são lidos e recusados com erro claro. Controles MIDI CC (`ccNNN`) são ignorados com aviso.

## Regras de saída

- Uma batida aceita = um pulso: tecla pressionada agora, solta depois de `holdMs`.
- Cada tecla tem seu próprio prazo de liberação; uma tecla pressionada nunca atrasa outra.
- **Conflito na mesma tecla** (a tecla recebe nova batida enquanto ainda está pressionada, por exemplo tom amarelo e
  prato amarelo no 4-lane, ambos no F): não há um segundo pressionamento; a liberação passa para agora + hold; conta
  como conflito. Um jogo que lê o teclado uma vez por frame não enxerga um solta+pressiona dentro do mesmo frame, então
  repressionar também não daria uma segunda batida.
- Ações e notas sem tecla são contadas, nunca enviadas.
- Toda tecla que o mapper pressionou é solta quando: a saída é desligada, Ctrl+Shift+F12, o dispositivo desconecta,
  o programa fecha, Ctrl+C, encerramento do processo, exceção não tratada. Teclas que o mapper não pressionou nunca
  são tocadas.

## Formato .yargbinds v4 (exportação de um conjunto)

`{ Name, Description, Version: 4, Mode, Family, Bindings: { "<ação>": { Parameters: {..}, Controls: [ { SourceLayout,
ControlName, Parameters: {..} } ] } } }`. Todos os valores de parâmetros são strings. Ações: `Drums.Kick`
(compartilhada) e `EliteDrums.*`, em que os nomes `FourLane*` e `FiveLane*` são os grupos de 4 e 5 lanes e o resto é
Elite Drums. Outras versões são recusadas. Importar o `bindings.json` do perfil do YARG (`BindingCollections`
indexado por GUID) fica para depois: o mesmo leitor por conjunto se aplica a cada coleção.

## Formato das sessões gravadas (`--record`)

CSV novo a cada sessão (o mapper se recusa a sobrescrever um existente). Linhas com `#` são comentários: perfil,
lanes, mudanças de hold e estatísticas finais. Uma linha por mensagem MIDI:
`time_ms,channel,type,note,velocity,actions,results,keys,output`, com ponto decimal. Quando uma nota pertence a mais de
uma ação, `actions`, `results` e `keys` vêm separados por `|`. `SessionRecord.ReadNotes` devolve as notas para replay
no `DrumProcessor`.

## Riscos

| Risco | Mitigação |
|---|---|
| Jogo ignora entrada sintetizada | Scan codes; documentado. Nada contorna proteções |
| Jogo rodando como administrador (UIPI) | Falha do SendInput é registrada; rode o mapper como administrador |
| Jogo lê o teclado por frame e perde um toque curto | `holdMs` ≥ um frame; ajustar na Fase 3 |
| Outro programa usando a porta MIDI (winmm é exclusivo) | Erro ao abrir é registrado; feche o YARG / MidiKey2Key antes |
| Índice do dispositivo muda ao reconectar | Reabre pelo nome, verificação a cada 1 s |
| Teclas padrão do GHWoR mudam (v2.0.0 lançada em 2026-12-18) | As teclas ficam no JSON do perfil |
| GHWoR ganha suporte nativo a bateria MIDI (estava no roadmap da v1.2.0) | O mapper continua útil para outros jogos que só aceitam teclado |

## Checklist da Fase 3 (com a bateria real)

Faça os testes 1 a 5 na tela de mapeamento com `--dry-run`: cada golpe aparece no cartão da lane como HIT ou com
o motivo da rejeição. Depois, saída real no jogo. Use **● Record session** (página Diagnostics) (um arquivo por teste, em `sessions/`) e
anote o que você tocou: "8 batidas", "perdi uma nota em 1:20". O CSV guarda cada mensagem MIDI, seu resultado e os
contadores finais, então uma batida perdida ou duplicada pode ser encontrada e reproduzida como teste.

1. Cada pad uma vez, fraco e forte: uma batida por golpe, golpes fracos como `BelowVelocity`.
2. Velocity no limite: batidas por volta de 35-37 nos tons do 4-lane.
3. Caixa + bumbo juntos, dois pratos juntos: as duas lanes disparam.
4. Viradas rápidas nos tons; sequências rápidas de bumbo (semicolcheias no andamento das músicas).
5. Repetições rápidas no mesmo pad: compare `Debounced` com o número de golpes.
6. Músicas inteiras no GHWoR a 60 FPS e na sua taxa de quadros habitual, com `holdMs` 15, 25 e 35.
7. Desconecte o cabo USB com a saída ligada: as teclas são soltas e a reconexão retoma.
8. Ctrl+Shift+F12 dentro do jogo: saída desligada, nenhuma tecla presa.
