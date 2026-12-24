# Design

## Stack

| Escolha | Motivo |
|---|---|
| C# / .NET 8 | Nativo no Windows, inicia rápido, P/Invoke simples. É o SDK instalado na máquina de desenvolvimento |
| NAudio.Midi **2.2.1** | Entrada MIDI winmm pequena e madura. A 3.x exige .NET 9; a 2.2.1 é netstandard2.0 |
| `SendInput` com `KEYEVENTF_SCANCODE` | Jogos que leem o teclado por raw input/DirectInput enxergam scan codes. Alguns ignoram entradas só com virtual key |
| `timeBeginPeriod(1)` durante a execução | A resolução padrão do timer é 15,6 ms, o que transformaria uma tecla de 25 ms em ~31 ms |
| System.Text.Json, xUnit | Nativos do .NET / padrão |
| WPF sem XAML, uma tela só | Tela mínima de mapeamento e teste, no estilo do YARG. A interface definitiva (XAML, editor completo) fica para a Fase 4 |
| Publicação self-contained, arquivo único (`win-x64.pubxml`) | `publish\MidiDrumMapper.exe` abre com duplo clique sem .NET instalado (~70 MB). O mesmo exe vai no instalador e no ZIP portátil (ver "Distribuição") |

**Inicialização sem argumentos** (duplo clique): o processo continua sendo `Exe` (console), para que `--list`,
`--monitor`, `--import` e `--console` funcionem no terminal; se o console pertence só a ele (duplo clique),
`FreeConsole` o fecha. Abre o último perfil (`%LocalAppData%\MidiDrumMapper\settings.json`); sem ele, a
configuração de primeiro uso (ver "Primeiro uso"). Cada perfil ganha uma janela (`ShowDialog` numa thread STA, pois só pode existir um `Application` por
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
  Help                    textos e ícone da ajuda contextual
tests/MidiDrumMapper.Tests  referencia só o Core
```

## Perfis

- **Kit da bateria** (`drums/<kit>.json`): criado uma vez com `--import` a partir do `.yargbinds` (que nunca é
  alterado) e depois editado pela tela. Guarda dispositivo, canal e, para cada ação dos três grupos mais o bumbo
  compartilhado, as notas com `minVelocity`, `debounceMs` e `mode`. `yargPressPoint` guarda o valor original do YARG
  até o threshold ser alterado. Salvo de forma atômica (arquivo temporário e troca), então uma queda no meio da
  gravação não corrompe o arquivo.
  - `pads` (opcional): as dez peças do desenho (`HiHat`, `HhPedal`, `Crash`, `Splash`, `Ride`, `Snare`, `Tom1`,
    `Tom2`, `FloorTom`, `Kick`), na ordem, e depois até 8 pads extras (`"piece": "Extra"`, com `kind` `Drum`,
    `Cymbal` ou `Percussion`), cada um com nome e as notas confirmadas que envia (zonas: pele, aro, borda). Uma nota
    fica em um pad só. Peça sem zona confirmada recebe as notas General MIDI dela (`DrumKit.GeneralMidiPads`) como
    sugestão (`DrumKit.Zones`, `IsSuggested`): mostradas em cinza (chip tracejado `038?` na barra do pad), nunca gravadas nem tratadas como zona até o
    usuário confirmar. Sem o campo não há zona confirmada e nada é gravado; o campo só aparece no arquivo depois que
    o usuário edita um pad. Peça ausente no arquivo fica sem zona. Os pads servem só ao desenho, às legendas e à
    lista de notas sem pad: o processamento MIDI usa as ações, não os pads, e tirar uma zona de um pad não tira a
    nota de lane nenhuma.
  - Ligar notas a uma lane (`DrumKit.Link`, com os filtros da primeira nota da ação, como o learn) só adiciona;
    mover (`Unlink` das outras lanes do layout, depois `Link`) é uma escolha explícita do menu, para uma batida não
    acionar várias lanes sem o usuário pedir.
  - Enquanto a tela espera uma batida para aprender (nota de lane ou zona de pad), `Session.Learning` faz a batida
    ser julgada e mostrada, mas nenhuma tecla é enviada ao jogo.
- **Perfil de jogo** (`profiles/*.json`): caminho do kit, grupo (`FiveLane`, `FourLane`, `Elite`), `holdMs` e
  teclas por ação. A tela reescreve o arquivo ao salvar (comentários não são mantidos).
- **Modo** (`Layouts.cs`): o que o jogo vê, por franquia. `Name` = franquia + modo, igual em toda a interface.

  | `layout` | Nome | Grupo de notas | Teclas padrão |
  |---|---|---|---|
  | `FiveLane` | Guitar Hero — 5 Lanes | `FiveLane` | D F J K L, Space, Backspace |
  | `FourLane` | Guitar Hero — 4 Lanes | `FourLane` | D F J K, Space, Backspace |
  | `RockBandFourLane` | Rock Band — 4 Lanes | `FourLane` | iguais às de cima |
  | `ProDrums` | Rock Band — Pro Drums | `FourLane` | nenhuma (`Available: false`) |

  - Os dois modos de 4 lanes têm as mesmas lanes, notas e processamento; só mudam os nomes (Star Power / Overdrive).
  - Pro Drums tem só as entradas lógicas (4 tambores, 3 pratos, bumbo, Overdrive). Fica visível e desabilitado no
    seletor até alguém confirmar que um port diferencia prato e tambor pelo teclado. Perfis Pro já existentes abrem
    normalmente.
  - **Star Power / Overdrive** é uma lane `Optional`: ação própria por grupo (`FiveLaneStarPower`, `FourLaneStarPower`,
    que não existem no YARG), acrescentada vazia em memória quando o arquivo da bateria não a tem. Nunca é pendente,
    sugerida, exigida no teste nem desenhada na pista. Uma ação só para os dois grupos faria um pad movido para Star
    Power em 5 lanes disparar também Overdrive em 4.
  - O campo `layout` do perfil é opcional e só é gravado por perfis criados com ele. Sem o campo, o layout é
    deduzido para exibição (FourLane com prato e tambor da mesma cor na mesma tecla = Guitar Hero — 4 Lanes, senão Pro Drums)
    e o processamento é exatamente o de antes.
  - Com `layout` de 4 lanes explícito (`FourLane` ou `RockBandFourLane`), as notas de cada prato alimentam a ação do tambor da cor
    (`Profile.ProcessorActions`): prato e tambor juntos viram um toque só (gate da ação), sem `CONFLICT`. A
    bateria não muda; Pro Drums continua usando as mesmas notas separadas.
  - Pendências (`Layouts.Pending`) e sugestões (`Layouts.Suggest`, só ações vazias, gravadas só pelo Accept,
    `Layouts.AcceptSuggestions`) consideram apenas as lanes do layout. As sugestões partem da peça (`PiecesOf`: ação →
    peças do pad), nesta ordem: zonas confirmadas da peça; notas da lane do outro modo que só essa peça alimenta;
    General MIDI, pulando notas que já são de outra peça. As duas primeiras aparecem como `FROM YOUR KIT`. Uma nota já
    calibrada em outra lane entra com os mesmos filtros. Limite conhecido: com os dois toms no Blue de 5 lanes em
    notas fora do General MIDI, não dá para saber qual é qual, e eles ficam sem sugestão em 4 lanes.
  - **Alcance de uma edição.** Notas e filtros de uma lane valem para os perfis da mesma bateria com o mesmo grupo de
    notas; bumbo, pads, entrada MIDI e canal, para todos; teclas e hold, só para o perfil aberto. O aviso
    `also applies to …` cita exatamente os afetados (`MappingWindow.Affected`).
  - Menu `⋯` do perfil em Mapping: New profile… (o passo 2 da configuração: layout, teclas e nome, na mesma bateria
    e na pasta do perfil atual; grava `layout`), New drum kit… (a configuração desde o passo 1, depois que a janela
    fecha e solta a entrada MIDI; Cancel volta ao perfil anterior), Duplicate…, Rename… e Open….
    `Profile.SaveAs` nunca sobrescreve um arquivo existente; Rename grava o novo e só então apaga o antigo.
- **Nota nova sem modelo** (learn ou Link numa ação vazia, sugestão GM aceita): min velocity 20 e debounce 25 ms
  (`Setup.NewNote`). Com 1, crosstalk e redisparo da pele viravam teclas; a bateria calibrada do dono usa 35-37 e
  25 ms. 20 ainda deixa passar toques leves de outras baterias; 25 ms ainda permite 40 batidas por segundo na mesma
  nota. Uma nota nova numa ação que já tem notas copia os filtros da primeira, como antes. Arquivos existentes e o
  import do YARG (que traz os valores do YARG) não mudam. Os valores devem ser confirmados medindo crosstalk e
  toques leves na bateria (Diagnostics, gravação de sessão).
- **Jogos** ficam só na documentação (tabela "Compatibilidade" do README, com as fontes), não no código nem na
  interface. Testados pelo dono: Guitar Hero: Warriors of Rock, Guitar Hero 5 e Guitar Hero: Metallica (5 Lanes) e Rock
  Band 2 (4 Lanes). YARG e Clone Hero leem a bateria MIDI direto e não precisam deste app.

## Primeiro uso

Sem último perfil válido, o exe abre a janela de configuração (`SetupWindow`, 720 × 700, ou a altura útil da tela se for menor), em vez do seletor
de arquivo:

1. **Drum kit.** Todas as entradas MIDI abertas ao mesmo tempo só para escuta (`MidiProbe`: nada é processado nem
   enviado). A primeira que recebe uma batida é escolhida, com o canal dela; depois de um clique do usuário, nada
   muda sozinho. Entrada ocupada por outro programa: `in use by another app`. Sem entrada: lista de verificação e
   `Connect my drum kit later` (dispositivo `null`, All channels). `Import from YARG…` usa o importador existente.
   Todas as entradas são fechadas em toda saída do passo (Continue, fechar, Open a profile, exceção), antes de a
   `Session` abrir a escolhida: o Windows dá cada entrada a um programa só.
2. **Game.** Os quatro modos em cartões, por franquia, com a pista de cada um; Pro Drums desabilitado. As teclas vêm do
   modo; clicar na caixa e apertar outra muda (`custom keys`, com `Restore defaults`). O nome do modo vira o nome
   sugerido do perfil.
   `Create and test pads` grava `drums\<kit>.json` e `profiles\<perfil>.json` (`"drums": "../drums/<kit>.json"`)
   em `Documentos\MIDI Drum Mapper\` (segue o redirecionamento do OneDrive); se a pasta não aceita gravação (acesso
   controlado a pastas, erro de sincronização), em `%LocalAppData%\MidiDrumMapper\`, com um aviso no status. Nomes
   sugeridos já saem livres; nome digitado que já existe mostra o erro e um nome livre. Nada é sobrescrito
   (`Setup.Create`), e se o perfil falha o kit recém-criado é apagado. Antes desse botão nada é gravado: fechar no
   primeiro uso sai do app e a configuração volta na próxima abertura.
3. **Test pads**, na própria tela Mapping: faixa `SETUP · STEP 3 OF 3` com `Configured n/N · Tested n/N` e ✓/○ por
   lane. Configurada = fora das pendências (aceitar sugestões configura). Testada = uma batida real com resultado
   `Hit` numa nota ainda ligada à lane (`Setup.TestedLanes`); aceitar nunca testa. O estado fica em `settings.json`
   (`Setup: { Profile, Tested }`) e a faixa volta na próxima abertura até `Save & Finish`; `Finish later` só a
   esconde nesta janela.

Último perfil apagado, mas há perfis nas pastas conhecidas (as duas pastas de dados, a pasta `profiles` acima do exe
e a do último perfil): a janela começa por `Open a profile`, com a lista, `Browse…` e `Set up a new kit`. Perfis
existentes nunca são movidos, copiados ou reescritos pela configuração. `MIDI_DRUM_MAPPER_HOME` põe pastas de dados
e `settings.json` sob uma pasta só: instalação limpa para testes.
- O threshold é guardado como **velocity mínima inteira** (1-127). Para velocities inteiras,
  `v/127f >= PressPoint` equivale a `v >= MinVelocity`, então o comportamento é idêntico ao do YARG e sem
  ambiguidade de arredondamento.

## Idiomas

Inglês e português do Brasil, nas janelas e no instalador. O texto em inglês fica no código e é a chave da tabela
`Portuguese.Texts` (Core): `Tr("texto")` ou `Tf($"texto {valor}")`. Texto sem tradução aparece em inglês, e `LangTests`
falha se faltar uma ou se ela perder um valor.
- **Qual língua** (`Lang.Pick`, chamado em `RunWindows` antes da primeira janela): a escolhida no menu `⋯`
  (`Language / Idioma`, em `settings.json`); senão a do instalador (`language.txt`); senão a do Windows. Instalar em outra
  língua que a da instalação anterior passa por cima da escolha do menu (`LanguageOver` guarda a língua do instalador
  naquele momento). Trocar vale na próxima abertura: os textos são lidos uma vez, ao montar as janelas.
- **Só em inglês:** linha de comando, CSV da sessão, traço detalhado do dry run e mensagens do .NET.
- **Arquivos não mudam com a língua.** Os nomes padrão dos pads são traduzidos só na tela (`_zones`); o arquivo da
  bateria continua com `Snare`.
- Este documento e o de design citam os textos em inglês, como estão no código.

## Distribuição

Um build só (`build/release.ps1`), dois pacotes em `artifacts\`, mais `SHA256SUMS.txt` e a assinatura dele (`docs/RELEASING.md`). A versão vem
só do `<Version>` do csproj; o script roda os testes, publica, confere o `FileVersion` do exe e monta os dois.
- **Instalador** (`installer/MidiDrumMapper.iss`, Inno Setup 7): por usuário por padrão, sem administrador
  (`%LocalAppData%\Programs\MIDI Drum Mapper`), com opção "para todos os usuários" (pede administrador). `AppId` fixo:
  atualizar reusa a pasta e fecha o app aberto. Desinstalar remove só a pasta do programa; os dados ficam em
  Documentos e `%LocalAppData%\MidiDrumMapper`, fora dela. O começo da instalação pergunta a língua (inglês ou
  português do Brasil), e a escolha vira `language.txt` ao lado do exe (ver Idiomas).
- **Portátil** (ZIP com a pasta `MIDI Drum Mapper\`): um `portable.txt` ao lado do exe põe pastas de dados e
  `settings.json` em `Data\` ao lado do exe (`AppPaths.Portable`), sem tocar em Documentos, sem a busca da pasta
  `profiles` acima do exe. Precedência: `MIDI_DRUM_MAPPER_HOME` > `portable.txt` > normal. Se `Data\` não aceita
  gravação, o erro do passo 2 pede para mover a pasta, sem falar de Documentos.
- Ícone (`src/MidiDrumMapper/app.ico`, 16/24/32/48/256 px): caixa de bateria com pele em `Accent` sobre grafite; 16 e
  32 px desenhados à parte para a grade de pixels. As imagens do instalador (`installer/wizard*.png`, 100% e 200%) usam
  o mesmo desenho.
- Sem assinatura digital do Windows (Authenticode) por enquanto: o SmartScreen avisa até o arquivo ganhar reputação.

## Atualização

Separada do MIDI: não usa `Session`, `KeyOutput` nem `DrumProcessor`. O núcleo fica em `MidiDrumMapper.Core/Updates` (testado
sem internet); `Updater` guarda o estado (um por processo, porque cada troca de perfil abre outra janela) e `UpdateWindow` só o mostra.
Rede, hash e extração rodam numa thread própria `BelowNormal`, uma tarefa por vez.

- **Consulta.** Lista pública de releases, uns 5 s depois de abrir e a cada 12 h; depois de falha, 1 h ou o que o GitHub pedir. Nunca com
  OUTPUT ligado nem gravando. Só contam versões maiores, sem rascunho nem pré-lançamento, que tenham o pacote desta cópia, o
  `SHA256SUMS.txt` e o `SHA256SUMS.txt.sig`.
- **Confiança.** Só HTTPS para `github.com`, `api.github.com` e `*.githubusercontent.com`, conferido a cada redirecionamento. A lista de
  hashes é assinada (ECDSA P-256, chave privada fora do repositório e do GitHub, pública em `Updater.PublicKey`). Os nomes levam a versão,
  então um pacote antigo assinado não passa por novo. O arquivo só perde o `.part` depois de conferido, e é conferido de novo e travado
  no clique de instalar.
- **Qual cópia é esta.** `portable.txt`: portátil. Chave do desinstalador (`AppId`) apontando para esta pasta: instalada, para um usuário
  (HKCU) ou todos (HKLM). Nenhuma: só a página de download.
- **Instalada.** Roda o instalador com `/SILENT /UPDATE=<sinal>`. Ele cria um mutex com esse nome em `PrepareToInstall`, e só então o app
  fecha; se sair antes (permissão negada), o app continua aberto. `DeinitializeSetup` reabre o app sempre, também após falha.
- **Portátil.** O exe novo, extraído em `Data\updates\<versão>`, roda com `--apply-update`, avisa que funciona, espera o antigo fechar, faz
  a cópia de segurança, troca cada arquivo com uma renomeação e abre a versão nova com `--updated <sinal>`. Sem o sinal de janela aberta
  antes de o processo acabar, restaura a antiga. O app não se troca enquanto roda: um exe de arquivo único pode reler partes de si mesmo.
- **Resultado.** `UpdatingTo` no `settings.json` é comparado com a versão na abertura seguinte, que mostra uma linha na barra de status.
- **Testes de ponta a ponta.** `build/update-test.ps1`: servidor em `127.0.0.1`, chave descartável e outro `AppId`, só em builds com
  `UPDATE_TEST`; `release.ps1` recusa publicar um desses.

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
