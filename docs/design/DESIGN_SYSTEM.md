# Design system — MIDI Drum Mapper

Interface de configuração de hardware para tocar jogos de ritmo com uma bateria eletrônica. Deve parecer um
painel de equipamento de áudio: técnico, sóbrio e responsivo. **A cor aparece apenas quando significa estado.**

Fonte única dos valores: `src/MidiDrumMapper/Theme.cs` (tokens) e `src/MidiDrumMapper/Theme.Styles.cs` (templates
dos controles). Não declare cores hex fora desses arquivos.

## Princípios

1. **Área de trabalho primeiro.** Pouca moldura: só divisores de 1 px onde algo precisa ser separado. Nada de cards
   dentro de cards.
2. **Cor = significado.** Os neutros grafite fazem a estrutura. `Accent` serve para foco, seleção e modo learn; as
   cores de estado (`Good`/`Bad`/`Warn`) indicam resultados; as cores das lanes identificam lanes.
3. **O estado é visível sem leitura.** OUTPUT ON/OFF, conexão, gravação e "não salvo" aparecem por cor e forma no
   cabeçalho, em qualquer página.
4. **Densidade alinhada.** Linhas repetidas com colunas fixas, como as tracks de uma DAW.
5. **Desempenho acima de efeito.** Ver "Regras de desempenho".

## Tokens

| Token | Hex | Uso |
|---|---|---|
| `Bg` | `#121315` | fundo da janela |
| `Surface1` | `#18191C` | barra de transporte, barra de status, grupos de lane, popups |
| `Surface2` | `#1F2024` | campos (TextBox, ComboBox), peças da bateria, listas |
| `Surface3` | `#2A2C31` | botão secundário, trilhas, hover de item |
| `Divider` | `#2E3036` | divisores de 1 px |
| `DividerStrong` | `#41444C` | contorno de peças, hover de campo, thumb de scroll |
| `Fg` | `#E6E7EA` | texto principal |
| `Fg2` | `#A2A6AF` | rótulos |
| `Muted` | `#8A8E97` | metadados, unidades, valores secundários, placeholders |
| `Accent` | `#4CC2E8` | foco, aba ativa, modo learn, marcador de threshold, Save com alterações |
| `Good` | `#3DD68C` | HIT, dispositivo conectado |
| `Bad` | `#F0524F` | rejeição por velocity, erro, dispositivo ausente |
| `Warn` | `#E8B23A` | rejeição por tempo (debounce, lane gate, no release), DRY RUN, não salvo, pendências |
| `WarnBg` | `#2E2614` | fundo de faixas e badges `Warn` (pendências, PAUSED) |
| `Rec` | `#E5484D` | gravação de sessão |
| `OutputOn` / `OutputOnFg` | `#2FB36A` / `#0B1A10` | botão OUTPUT ligado e faixa de 2 px no topo |
| `OutputOff` / `OutputOffLine` / `OutputOffFg` | `#2A1D1F` / `#5A2A2C` / `#E9A9A7` | OUTPUT desligado, fundo do Delete em hover |
| `Bronze` | `#8A7443` | contorno dos pratos |
| `HeadFill` / `ShellFill` | gradientes `Surface3`→`Surface2` / `Surface2`→`Bg` | pele e casco das peças da bateria (estáticos, criados uma vez) |
| `BronzeTint` / `BronzeGroove` | `Bronze` a 18% / 35% | corpo dos pratos / sulco e cúpula |

**Lanes** (`LaneColor`, brushes em cache): Red `#E53935`, Yellow `#FDD835`, Blue `#1E88E5`, Orange `#FB8C00`,
Green `#43A047`, Kick `#A64BD1`. A cor do Kick foi clareada para dar contraste de 3:1 sobre o fundo grafite. Lanes
aparecem como faixa de 3 px, ponto ou brilho, nunca como fundo de texto.

**Contraste de texto.** Todo texto deve ter pelo menos 4,5:1 sobre a superfície onde está. Medidos: `Fg2` 7,21 (Surface1)
 e 6,67 (Surface2); `Muted` 5,35 (Surface1) e 4,96 (Surface2). `Muted` não serve para texto sobre `Surface3` (4,26).
 Valores anteriores: `Muted` `#6C7079` tinha 3,54 e 3,28, abaixo do mínimo.

`Dim` é alias de `Fg2`, mantido para DrumKitView.

## Tipografia, espaçamento, geometria

- **Fontes.** UI: `Segoe UI Variable Text, Segoe UI` (`Theme.Ui`). Mono: `Cascadia Mono, Consolas` (`Theme.Mono`)
  para números de nota, velocity, ms, teclas, log e barra de status.
- **Tamanhos.** 11 (badges), 12 (rótulos, metadados, unidades, barra de status), 13 (corpo e controles), 14 SemiBold (nome
  da lane), 16 SemiBold (títulos de página no futuro).
- **Pesos.** Só 400 e 600. `T(..., bold: true)` aplica SemiBold.
- **Espaçamento.** 4 / 8 / 12 / 16 / 24.
- **Raios.** 3 (meter, badge), 4 (controles e grupos), 6 (painéis).
- **Alturas.** 28 para controles padrão, 24 para controles dentro de linhas, 32 para OUTPUT, 34 para abas.

## Componentes

| Componente | Como usar |
|---|---|
| `Btn(text, click, minWidth)` | Botão secundário (`Surface3`). |
| `Btn(..., variant: "Primary")` | Ação principal com accent, uma por tela: o Save com alterações; na configuração, Continue / Create and test pads / Open; com a faixa de setup, `Save & Finish` (o Save da barra fica secundário). |
| Escolha (`RadioButton`, estilo `Choice`) | Caixa `Surface1` raio 4 com anel de 14 px; hover `Surface2`; escolhida: contorno e anel `Accent` com ponto de 6 px; desabilitada: sem anel, texto com contraste normal. Linhas de entrada MIDI (40 px), cartões de modo e lista de perfis da configuração. |
| `Help.Icon(about, texto)` | "i" num círculo de 14 px (área de 20 × 20), `Muted`, `Fg` no hover, anel de foco padrão. Vai logo depois do rótulo que explica. O tooltip (até 300 px) abre com mouse, Tab ou clique e fecha com Ctrl ou Esc; abre para baixo, ou para cima nos cabeçalhos de tabela e contadores, para não cobrir os valores. Textos simples, só em `Help.cs`, com tradução: o que é, quando aumentar, quando diminuir. Um ícone por conceito, no cabeçalho, nunca por linha. |
| `Btn(..., variant: "Ghost")` | Ações discretas em linhas: + Add note, Re-learn, Hold −/+. |
| `Btn(..., variant: "Danger")` | Ghost que fica vermelho apenas no hover (Delete). |
| Aba (`RadioButton`, estilo `Tab`) | Texto com sublinhado accent de 2 px. Navegação entre páginas. |
| `Combo(width)` | Campo plano; popup em `Surface1`; item selecionado em accent. |
| `TextBox` | Borda `Divider`, borda accent no foco. Uma borda `Bad` atribuída em código sinaliza valor inválido. |
| `CheckBox` | Caixa de 14 px, raio 3, contorno `DividerStrong`; marcada: contorno e marca `Accent`. Texto 12 `Fg2`, `Fg` no hover, anel de foco padrão. |
| `ProgressBar` | Trilha de 6 px `Surface3`, raio 3, preenchimento `Muted`. Avança em passos de 1%, sem modo indeterminado nem animação. |
| `Slider` | Trilha de 4 px, preenchimento `Muted`, thumb claro que fica accent no hover ou ao arrastar. |
| `ScrollBar` | 10 px, sem setas. |
| Grupo de lane | `Surface1`, raio 4: as linhas de nota à esquerda e a célula da lane à direita. Borda accent de 1 px durante o learn. Lane sem nota: `No note yet. Press + and hit a pad.` em `Muted`. |
| Linha de nota | Colunas fixas, iguais às do cabeçalho `PAD · NOTE · LAST HIT · MIN VELOCITY · DEBOUNCE` (`MappingWindow.Columns`): pad com ícone de tambor ou prato (112 px), nota em mono (`036 C2`, 72), meter com valor e veredito (222), Min velocity (132; +104 com o valor YARG a partir de 1300 px, senão no tooltip), Debounce (148) e Re-learn/Delete (120). Abaixo de 1000 px o Debounce passa para a segunda linha, sob o meter. A ordem visual é a ordem do Tab. |
| Linha de sugestão | Mesma grade: pad, tag `FROM YOUR KIT` (notas que a bateria já tem) ou `GM SUGGESTION` (palpite) (10 SemiBold `Fg2`, contorno `DividerStrong`), as notas sugeridas em chips mono tracejados 3/2 (a primeira em `Fg` SemiBold, as demais em `Muted`) e `not confirmed · hit the pad to check` (só `hit the pad to check` em `FROM YOUR KIT`) em `Muted`. A dica desce para uma 2ª linha só quando não cabe ao lado dos chips; o pad, Accept (secundário) e Learn (Ghost) ficam alinhados ao topo. Nada é gravado até o Accept. |
| Célula da lane | Coluna de saída à direita da linha, com a mesma largura da coluna SAÍDA (224 px; 180 abaixo de 1000 px) e faixa de 3 px na cor da lane. A 1ª linha tem 32 px, como uma linha de nota: nome 14 SemiBold (ações YARG no tooltip); em 4 Lanes, glifos de tambor e prato depois do nome, lado a lado (empilhados abaixo de 1000 px); ponto `Warn` de 7 px quando a lane está pendente; `+` (learn) e a caixa da tecla (60 px; 88 px no Star Power, para caber `Backspace`; mono 12, borda `Warn` sem tecla). Quando nome, glifos e ponto não cabem ao lado de `+` e da tecla, os dois descem para a 2ª linha, à direita (`FitCells`, no build, na troca estreito/largo e quando muda a pendência). Reticências só como último recurso. |
| Lane opcional | Star Power (Overdrive no Rock Band): último grupo, faixa `Fg2`. Sem nota: `Optional. Press +, then hit the pad or pedal that will turn it on.` em `Muted`. Sem ponto de pendência, sem ✓/○, sem borda `Warn` na tecla vazia e fora da pista. No `+` e no Re-learn, um pad que já toca outra lane abre a escolha Move / Also link; fechar não muda nada. |
| Menu (`ContextMenu`/`MenuItem`) | `Surface1`, borda `DividerStrong`, sem sombra; item com padding 10,5,24,5, mínimo 150 px, hover `Surface3`. Usado no menu `⋯` do perfil (New profile…, New drum kit…, Duplicate…, Rename…, Open…, Language / Idioma, Updates…). |
| Estado sem batida | O valor mostra `—` e o veredito mostra `no hit yet`, ambos em `Muted` peso 400. Na primeira batida ganham a cor do resultado e passam a SemiBold. |
| Meter | 120 × 6 px. Fora de batida o preenchimento é `Muted`. Numa batida ganha a cor do resultado e esmaece em 400 ms. O marcador accent de 2 px é o Min velocity. |
| Badges de estado | DRY RUN (contorno `Warn`), ● REC (`Rec`), ● Unsaved (`Warn`). Ficam à direita da barra de transporte. |
| Lista com cauda (`TailList`) | ListBox virtualizada (Recycling, rolagem por item, sem barra horizontal) com limite de linhas. Segue as novas linhas só quando o usuário está no fim; rolado para cima, cada remoção da linha mais antiga desloca o offset em uma linha, e a linha lida não se move até ser removida. Ao redimensionar enquanto segue, continua no fim. Home, End e Ctrl+End funcionam como no ListBox. Usada no Monitor (500) e no log (300). |
| Foco em linha de lista | `RowFocus`: contorno accent de 1 px, raio 2, desenhado dentro da linha. Seleção em `Surface3`, hover em `Surface1`. |

## Textos

- Todo texto visível, tooltip e nome de acessibilidade passa por `Tr`/`Tf`, com a tradução em `Portuguese.cs`. Uma frase por
  chave: singular e plural são textos separados, sem juntar pedaços traduzidos.
- Iguais nas duas línguas: Hold, Debounce, lane, pad, Star Power, Overdrive, nomes dos modos e das teclas.
- As larguras são as mesmas nas duas línguas: se o português não cabe, encurte o texto. Conferir a 760 e 1100 px.

## Estrutura da janela

Faixa OUTPUT de 2 px, depois a barra de transporte e as abas. A página ocupa o centro e a barra de status fica
embaixo.

- **Barra de transporte.** Grid `Auto | * | Auto`: o OUTPUT (132 × 32) fica à esquerda, centrado na altura da barra, como âncora; os grupos `Hold − n ms +` | `Profile [..] ⋯` | `MIDI [dispositivo][canal] ● estado` (36 px de altura, 24 px entre eles) quebram ao lado dele, então em janela estreita `Hold` e `MIDI` ficam alinhados à mesma esquerda. Abaixo de 1000 px o texto `connected` some e só o ponto fica (o tooltip dele nomeia a entrada), para o grupo MIDI não cortar. À direita ficam os badges e o Save. O nome do layout não fica na barra: em Mapping ele está na legenda GAME; em Monitor e Diagnostics aparece na barra de abas, à esquerda de Support Project (`GUITAR HERO — 5 LANES`, 11 SemiBold `Muted`).
- **Support Project.** Botão Ghost de 26 px na ponta direita da barra de abas, no mesmo lugar nas três páginas: coração de 12 px só em contorno e texto 12, na cor do botão (nunca vermelho, que significa erro ou gravação). Abre `SupportWindow`, modal de 520 px, e só por clique: nada a abre sozinha. Título 16 SemiBold, uma frase `Fg2` e um bloco por método de contribuição: QR à esquerda (módulos `Bg` sobre `Fg`, 4 px por módulo com a margem, 148 px), legenda 11 SemiBold `Muted`, instrução, link numa caixa somente leitura e botão secundário; a falha ao abrir o navegador aparece em `Bad` ao lado do botão. Outro método entra como mais um bloco embaixo, depois de uma linha `Divider`. Rodapé `Surface1` de 56 px com o agradecimento e Close. Sem ação Primary, para não pressionar. O foco começa no link, nenhum botão responde ao Enter e, ao fechar, o foco vai para a aba ativa: com OUTPUT ligado, o bumbo (Espaço) apertaria um botão em foco. Textos em constantes no topo do arquivo. O QR é um desenho fixo do link: troque os dois juntos.
- **Atualização.** Botão Ghost de 26 px à esquerda do Support Project, com a mesma receita (`Theme.EntryFace`): seta de 12 px em contorno e texto 12 em `Fg`, sem cor de estado, animação nem porcentagem. Só aparece quando há versão nova: `Update X`, `Downloading…`, `Update ready`. Abre `UpdateWindow`, modal de 520 px, e só por clique (também em `Updates…` no menu `⋯`): título 16 SemiBold, versões em mono 13, notas em texto puro num campo de 200 px com rolagem, linha de estado de 52 px com o botão da operação em curso e rodapé `Surface1` de 56 px com `Check automatically` à esquerda, a ação Primary e Later/Close à direita. A altura não muda entre os passos. Instalar fica desabilitado com OUTPUT ligado ou gravando; desligar não instala. Nenhum botão é padrão nem recebe o foco (o bumbo envia Espaço): ele fica nas notas e, ao fechar, volta para a aba. Erros em `Bad`, uma frase simples.
- **OUTPUT e Dry Run.** Ligado de verdade: `OUTPUT ON` em `OutputOn` e faixa verde de 2 px no topo. Em dry run (`--dry-run`, as teclas só vão para o log) o ligado é âmbar e diz o que é: `DRY RUN ON` em `Warn` sobre `WarnBg`, faixa de 2 px `Warn`, além do badge DRY RUN. Desligado: `OUTPUT OFF` nos dois modos.
  `MIDI [dispositivo][canal] ● estado`. À direita ficam os badges e o Save. Em janela estreita os grupos passam
  para uma segunda linha.
- **Barra de status.** Última linha de log à esquerda, com reticências e o texto inteiro no tooltip; ela sempre fica com pelo menos 240 px. À direita, o resumo `N messages · N hits · N send failures · <latência>` com os contadores reais (`Received`, `Hits`, `SendFailures`) e `LatencyText()` sem conversão. As falhas ficam em `Bad` quando passam de zero. As rejeições não são somadas: uma nota pode atingir duas lanes e seria contada duas vezes. O tooltip mostra `Stats.ToString()` completo. Com contadores na casa dos milhões, a 800 px o fim da latência pode ser cortado; o tooltip continua completo.
- **Mapping.** De cima para baixo: faixa SINAL, bateria e saída do jogo, faixa de pendências (só quando há), cabeçalho das colunas e os grupos de lane. Tudo usa duas colunas: entrada à esquerda, em grafite neutro, e saída à direita, na cor das lanes (224 px; 180 abaixo de 1000 px). A bateria tem altura máxima de 210 px (260 px a partir de 1300 px) e nunca mais que 30% da janela; a saída fica em 1:1 dentro do mesmo teto.
- **SINAL.** Faixa de 40 px em `Surface1`. À esquerda, `SIGNAL` (11 SemiBold `Muted`) e o caminho da última batida em uma linha de 13 px: `note 042 F#2   v 90   ›   pad Hi-hat   ›` (`no pad` se nenhum pad envia a nota) em `Fg2` e o veredito com detalhe em SemiBold na cor do resultado (`HIT   90 ≥ 35`, `too weak   18 < 35`, `debounce repeat within 25 ms`, `not mapped   · GM suggests Orange cymbal`); o veredito termina em `…` se não couber. Antes da primeira batida: `No hits yet. Hit a pad.` À direita, na coluna de saída, a faixa de 3 px e o nome da lane (14 SemiBold) e a tecla enviada num keycap de 24 px (mono 13, contorno na cor da lane), ou `not sent` / `no key`. São só dois TextBlocks e a faixa nunca muda de tamanho (`SizeFence`), por isso não há negrito dentro do caminho.
- **Bateria (entrada).** Bateria eletrônica vista do banco do baterista (`DrumKitView`, canvas 720 × 210 num Viewbox centrado), cada peça num lugar fixo: rack curvo em dois postes, tons lado a lado sobre a torre do bumbo (pad redondo, batedor e pedal), caixa baixa à esquerda presa ao poste, surdo à direita com duas pernas, pratos em braços do rack, hi-hat num tripé com o pedal na base e o módulo preso ao poste esquerdo, cujo LED pisca em `Good` a cada mensagem MIDI. Hi-hat, pedal, caixa e bumbo aparecem sempre; as outras peças só quando têm nota na bateria, nota sugerida ou já foram tocadas (o lugar delas fica vazio, nada se move). Volume estático: pele `HeadFill` com anel de malha `Divider`, casco `ShellFill` com contorno fixo `DividerStrong`, pratos em `BronzeTint` com sulco e cúpula `BronzeGroove`. Aro da peça mapeada em `Muted` (5,3:1); peça sem nota com aro tracejado 4/3 `DividerStrong` (pratos: `Bronze` tracejado), nome em `Fg2` e `not mapped` ou `GM 049?` (sugestão; texto completo no tooltip) em `Muted`. Rótulos 13 SemiBold e mono 12; quando o canvas encolhe (janelas estreitas) eles crescem no canvas para ficar com pelo menos 11 / 10,5 px na tela. Numa batida o aro e o brilho assumem a cor do resultado (`Fg` HIT, `Bad` too weak, `Warn` tempo, `Fg2` sem lane) e voltam em 400 ms. Peça selecionada: aro e nome em `Accent`.
- **Saída do jogo.** `GameOutputView` desenhada em 1:1 na largura da coluna (224 ou 180 px × 210, refeita só quando a largura troca), num painel `Surface1` de raio 6 com a legenda `GAME` + nome do modo (`Fg` SemiBold; só o nome abaixo de 1000 px). Pista `Bg` com contorno `DividerStrong`, três linhas de compasso `Surface3` e um pé de 3 px na cor da lane sob cada coluna. Gemas de 18 px: tambor arredondado, prato pontudo; a tecla tem o formato da gema (redonda ou sextavada), em mono 12. 4 Lanes: gema de tambor com marca de prato. Pro Drums: gema do prato 28 px acima da do tambor e a tecla dele na segunda fileira. Lane pendente: gema tracejada `Warn`, tecla `?` tracejada e `!` embaixo. Numa batida que vira tecla, a coluna (20%) e a tecla acendem na cor da lane por 400 ms. Lane selecionada: moldura `Accent`, mantida quando a pista é refeita. Elite (sem layout): `No highway for this group.`
- **Seleção ligada.** Clicar numa peça da bateria, numa lane da saída ou numa célula de lane destaca em `Accent` as três coisas ligadas: a peça, a lane e as linhas da tabela (faixa de 2 px à esquerda). Novo clique ou Esc limpa. Só pelo mouse; a tabela traz a mesma informação pelo teclado.
- **Barra do pad.** Clicar numa peça abre a barra do pad no lugar da faixa SINAL (mesmos 40 px e mesmas colunas: nada abaixo se move); Esc, novo clique na peça ou clique numa lane volta ao SINAL, que continua recebendo as batidas. Entrada: `PAD` (11 SemiBold `Muted`), nome em 14 SemiBold `Accent`, os chips de zona e, à direita, botões de 26 px e texto 12: `Save as zones` (só quando todas as zonas são sugestões; só rotula o desenho, não testa nada nem muda lanes), `Rename` (Ghost), `+ Zone`, `Link to lane ▾` (desabilitado sem zona salva) e `Delete` (Danger, só pads extras). Saída: faixa de 3 px na cor da primeira lane e `feeds Red, Blue` ou `feeds no lane` em `Muted`. Com a barra aberta, a legenda da bateria fica em `Warn` (`whole kit: also applies to …`). `+ Zone` espera a batida com moldura `Accent` de 1 px na barra e a instrução no status (`Accent`, começando por `Keys not sent ·` para não ser cortada em janela estreita); enquanto espera (e no learn das lanes) nenhuma tecla vai para o jogo (`Session.Learning`) e o SINAL mostra `not sent`.
- **Chip de zona.** Mono 12 em moldura `DividerStrong` de raio 3: contínua com `×` (tira a zona do pad; as lanes mantêm a nota) para zona confirmada, tracejada 3/2 com `?` em `Fg2` para sugestão General MIDI. Um ponto de 6 px na cor de cada lane que a nota alimenta. Clique: menu com `Save as a zone of …` (sugestão), `Link to lane…` e `Remove from …`. Os chips que não cabem viram `+N` (Ghost, 22 px), cujo menu lista cada um e abre o menu dele.
- **No pad.** Notas tocadas na sessão que nenhum pad envia, à direita da legenda da bateria (linha fixa de 24 px, até 60% dela; o resto em `+N`): `NO PAD` (não `UNASSIGNED`: a nota pode já alimentar uma lane) e chips tracejados `022 ×3` (contagem em `Muted`, ponto da lane se a nota já alimenta uma). Nunca atribuídas sozinhas. Menu: `Add to pad…` (as peças, com as zonas confirmadas de cada uma), `Create new pad…` (nome, tipo Drum / Cymbal / Percussion e nota) e `Link to lane…`. O chip só é criado na primeira batida da nota; depois só o texto da contagem muda.
- **Link to lane.** Menu de lanes (ponto, nome, tecla em mono `Muted`). Nota sem lane: uma lista. Nota que já tem lane: duas seções, `MOVE · feeds only the lane picked (now Red)` (substitui: tira a nota das outras lanes do layout; a lane atual aparece com `✓`, desabilitada) e `ALSO LINK · keeps its lanes: one hit, several keys` (adiciona, só lanes que ainda não a têm). Sem submenus: um item com `…` fecha o menu e abre o próximo no mesmo lugar.
- **Pads extras.** Até 8 pads próprios (terceiro tom, segundo prato, cowbell) numa fileira sob o chão da bateria, separada por uma linha `Divider`: tambor pequeno, prato pequeno ou bloco de percussão, a cada 86 px, com o rótulo centrado embaixo (até 84 px). O canvas passa de 210 para 266 de altura e a bateria ganha a altura proporcional em vez de encolher (ainda dentro dos 30% da janela).
- **Pad na tabela.** Coluna PAD: nome do pad da zona; em `Fg2`, sem `?`, quando é só sugestão General MIDI (um `?` em cada linha de um perfil que funciona parecia dúvida; o `?` fica nos chips da barra do pad); `no pad` em `Muted`. O SINAL diz `pad Snare` ou `no pad`. A coluna LAST HIT guarda o último hit de cada linha quando uma edição reconstrói a tabela.
- **Faixa de setup (passo 3).** Só num perfil criado pela configuração, até `Save & Finish`: acima do SINAL, `Surface1` raio 4, sem cor de estado. À esquerda `SETUP · STEP 3 OF 3` (11 SemiBold `Muted`) e o título (14 SemiBold: `Test your pads` ou `Ready to play`); no meio `Configured n/N · Tested n/N` (13) e uma linha de ajuda (12 `Fg2`: o que bater, `Not yet: …`, ou `Click into the game first, then press Ctrl+Shift+F12 to turn output on.`); à direita `Finish later` (Ghost) e `Save & Finish` (Primary só com alterações não salvas ou com todas as lanes prontas; antes disso, secundário). Com o atalho global tomado por outro programa, a linha de pronto diz para ligar o Output na janela e depois clicar no jogo. Marca na célula da lane, depois do nome: `✓` `Good` (uma batida chegou) ou `○` `Muted` (configurada, sem batida); a lane pendente mantém só o ponto `Warn`. Atualizada em edições e na primeira batida de cada nota, nunca por tick.
- **Configuração (primeiro uso).** Janela própria de 720 × 700, limitada à altura útil da tela (o corpo rola, a barra e o rodapé ficam): barra `Surface1` de 44 px com o título 16 SemiBold, passos no estilo `Tab` sem clique (`✓ Drum kit`, `2 Game`, `3 Test pads`), corpo com 20 px de margem e rodapé `Surface1` de 56 px (secundárias Ghost à esquerda; Back e a ação Primary à direita). Títulos de página 16 SemiBold com uma linha `Fg2`. Nenhum caminho de arquivo, número de nota ou selo de compatibilidade na interface.
  - **Drum kit.** Linhas `Choice` de 40 px: nome 13 SemiBold e, numa coluna de 170 px, ponto de 7 px e estado 12: `waiting for a hit` (`Muted`), `hit received` (`Good`), `in use by another app` (`Warn`, tooltip para fechar YARG ou DAW). Última linha `Connect my drum kit later` (`Fg2`) / `pick it later in Mapping`. Sem entrada: subtítulo `Your drum kit shows up here once it is connected.`, `No drum kit found.` e a lista com marcadores em 12 `Fg2`. Abaixo, `Kit name` e `Channel` (`All channels`, 1-16) com `found from your hits` em `Muted`. Rodapé: `Open a profile…`, `Import from YARG…`, `Continue`.
  - **Game.** Uma linha de quatro cartões `Choice` de 165 px sob as legendas `GUITAR HERO` e `ROCK BAND` (11 SemiBold): anel na linha do nome (14 SemiBold), descrição 12 `Fg2` e a `GameOutputView` real, sem teclas. Pro Drums desabilitado: `Coming later` em `Muted`, pista a 35%, fora do Tab. Painel `Surface1`: nome do modo, `default keys` ou `custom keys` + `Restore defaults` (secundário, 26 px; as teclas editadas de cada modo ficam enquanto a página está aberta), `Profile name` e a grade de lanes em 3 colunas (faixa de 3 px na cor, nome 13 SemiBold, os pads que costumam tocar a lane em 11 `Muted`, caixa de 88 px mono que captura a tecla; vazia com borda `Warn`). Star Power ou Overdrive numa linha própria com `Optional. Give it a pad later in Mapping.`
  - **Erro de nome.** Linha 12 `Bad` sob o formulário, borda `Bad` na caixa e o botão `Use "X 2"` com o próximo nome livre. Falha ao gravar: `Couldn't save your setup. Nothing was changed. …` (sem caminho nem texto da exceção, que fica no tooltip do botão) e a ação vira `Try again`.
  - **New profile…** O passo Game sozinho: título `New profile`, `Kit: <kit>` à direita em `Muted`, sem passos, rodapé `Cancel` / `Create profile`.
  - **Open a profile.** Último perfil apagado: lista `Choice` de 52 px (nome 13 SemiBold, `<layout> · kit <kit>` 12 `Muted`, mais `· in Documents` / `· in the app's folder` quando o mesmo nome existe em duas pastas; caminho no tooltip), mais recente primeiro; rodapé `Browse…`, `Set up a new kit`, `Open`.
- **Pendências.** Calculadas só com as lanes que o layout usa. Faixa `WarnBg` com ponto `Warn`: `N lanes can't be played yet. … have no note; … has no key.` e o botão `Accept N suggestions` quando há sugestões GM. A lane pendente mostra o ponto na célula, a borda `Warn` na caixa da tecla e o tratamento pendente na saída.
- **Bateria compartilhada.** A legenda da bateria (nome da bateria em `Fg` SemiBold) diz `used by N profiles` ou `used by this profile only`. Enquanto o foco está num controle da bateria (nota, Min velocity, Debounce), a mesma legenda passa a `Warn` e diz o alcance: `4-lane notes: also applies to a, b` (notas e filtros de uma lane: perfis com o mesmo grupo de notas) ou `whole kit: also applies to a, b, c` (bumbo, pads, entrada MIDI, canal). Sem outro perfil afetado, não aparece. Cita só os outros perfis, no máximo três nomes e depois `+N more` (cabe a partir de 760 px; o tooltip diz o que é compartilhado). Fica na legenda, e não numa faixa nova, para o layout não pular enquanto se arrasta um slider.
- **Páginas sem título.** Monitor e Diagnostics começam por uma barra de 40 px com as ações; a aba já nomeia a página.
- **Monitor.** Barra: `[Pause] [Clear]` e `N / 500 messages` em `Muted`; à direita `● Live` (`Good`) ou o badge `PAUSED · N not shown` (`Warn` sobre `WarnBg`). Em pausa o botão vira `Resume` (Primary). A pausa continua descartando e contando as mensagens. Estado vazio centralizado em `Muted`: `No MIDI messages yet. Hit a pad.`; em pausa: `Paused. New messages are not kept until you resume.`
- **Tabela de eventos (Monitor).** Colunas `Theme.MonitorColumns` = 84, 40, 80, 84, 40 e o resto para o resultado; o cabeçalho (11 px, `Muted`) usa as mesmas larguras. Tudo em mono 12, linha de 18 px:

  | Coluna | Alinhamento | Cor |
  |---|---|---|
  | time ms (`F1`, desde o início da sessão) | direita | `Muted` |
  | ch | direita | `Fg2` |
  | type (recuo 16) | esquerda | NoteOn `Fg`; release (NoteOff ou velocity 0) `Muted`; CC, Pitch, PolyAT, ChanAT `Accent` |
  | note (`038` + nome) | esquerda | número `Fg`, nome `Fg2` |
  | vel | direita | `Fg`; 0 em `Muted` |
  | result (recuo 16) | esquerda | ponto de 7 px na cor da lane, nome da lane em `Fg2`, resultado na cor semântica |

  Resultados, iguais aos de Mapping: `HIT → tecla` `Good`; `too weak` `Bad`; `debounce`, `lane gate`, `no release` `Warn`; `release`, `not mapped`, `release, not mapped` `Muted`; CC e afins mostram `value N` em `Fg2`. Até duas lanes por linha e `+N` em `Muted` para as demais. O que não cabe termina em `…`; o tooltip e o nome de automação da linha trazem o texto inteiro.
- **Diagnostics.** Barra: `[● Record session]` e `○ not recording` (`Muted`); gravando: `[■ Stop recording]`, `● REC` (`Rec`) e o nome do arquivo em mono (caminho completo no tooltip). À direita, `Open sessions folder` e `Reset counters` (Ghost). Ordem do Tab: Record, Open sessions folder, Reset counters, log.
- **Contadores (Diagnostics).** Um único bloco `Surface1` com quatro grupos de rótulo 11 SemiBold `Muted`: ACTIVITY (MIDI messages, Hits, Releases), REJECTIONS (Too weak (velocity), Debounce, Lane gate, No release), INTEGRITY (Send failures, Key conflicts, Not mapped, Keys down / up) e PERFORMANCE (latência MIDI → tecla, `LatencyText()` como vem). Valores em mono 13 alinhados à direita, com separador de milhar. Ênfase: zero em `Muted`; atividade em `Fg`; velocity e send failures em `Bad` (falhas em SemiBold); debounce, lane gate, no release, conflitos e not mapped em `Warn`. Texto e cor só mudam quando o valor muda.
- **Grade dos grupos.** Quatro colunas a partir de 880 px de largura da página, senão 2 × 2 (nunca 3 + 1). Cada grupo tem no máximo 260 px, para o rótulo ficar perto do valor. O bloco rola por dentro quando a altura não basta, e o log mantém pelo menos 120 px. Com falhas de envio aparece, abaixo do bloco, a dica em `Bad` sobre executar como administrador.
- **Log.** Cabeçalho `Log` e `last 300 lines` à direita. Linha de 18 px: hora `HH:mm:ss` mono `Muted` (72 px) e mensagem mono com reticências e tooltip completo. A cor vem só de prefixos ancorados das mensagens conhecidas (`DiagnosticsView.LogBrush`); uma palavra solta, como "error" no nome de um dispositivo, nunca colore a linha:

  | Cor | Mensagem (início e, quando indicado, fim) |
  |---|---|
  | `Bad` | `SendInput failed for `…; `Cannot open MIDI device '`…; `MIDI error message 0x`…; `The update wasn't installed. You still have version `… |
  | `Warn` | `MIDI device '`… `' disconnected.`; `Waiting for a MIDI input matching '`…; `CONFLICT `… ` still down, hold extended`; `Global hotkey `… ` Use Enter in this window.` |
  | `Muted` | trace detalhado: `DOWN `…, `UP   `…, `note nnn vel `… |
  | `Fg` | todo o resto, inclusive mensagens desconhecidas |

  Mensagem nova no código: acrescente o prefixo à tabela e ao teste do harness, ou ela fica neutra.
- **Teclado.** O Tab segue a ordem visual: OUTPUT, Hold − e +, Profile, dispositivo, canal, Save, as abas (uma única parada; as setas trocam de aba e Espaço seleciona), Update (quando há), Support Project, depois, em cada grupo, sliders, caixas, Re-learn e Delete (ou Accept e Learn) de cada linha e, por fim, + e Key da lane. O menu `⋯` do perfil fica logo depois do Profile. Todo controle sem texto visível recebe `AutomationProperties.Name`, com o número da nota quando se repete entre linhas. No Monitor, depois de Support Project: Pause, Clear e a lista; no Diagnostics: Record, Open sessions folder, Reset counters e o log. Nas listas, setas, Home, End e Ctrl+End movem o foco de linha. Contadores não recebem foco, mas têm nome de automação.

## Regras de desempenho

- Nenhum `Effect` (sombra, blur) e nenhuma animação nova. O único movimento é o fade de 400 ms de meter e
  bateria.
- O `Tick` de 16 ms só altera a interface quando o valor muda (veja os campos `_shown*` em `MappingWindow`). Brushes
  são estáticos e congelados; strings de velocity vêm de uma tabela fixa.
- O layout muda em `SizeChanged`, nunca no `Tick`.
- Cor que muda a cada batida em `Shape` vai num `SolidColorBrush` mutável da própria peça (só `Color` muda). Trocar `Stroke` invalida a medida do shape. Gradientes e formas estáticas da bateria e da pista são criados uma vez (build, resize), nunca por batida. Medido no Mapping (harness, mesma máquina, alternando com o HEAD anterior à Etapa 3): a interface custa cerca de 1,4× o HEAD por batida (mediana 2,7 contra 1,9 ms sob carga; 1,75 contra 1,1 ms numa medição anterior sem carga), com batidas isoladas, em sequência rápida ou três notas no mesmo tick. A diferença é o texto da faixa SINAL (cerca de 150 µs por TextBlock alterado). O caminho MIDI → tecla não passa pela interface: `OnMidi` mede o mesmo (cerca de 62 µs).
- Linhas de listas longas: um elemento por linha. O Monitor desenha cada linha em `MonitorLine` (glyph runs). Medido com
  10.000 eventos: cada TextBlock no template custa cerca de 15 KB e 0,2 ms por batida, porque a linha reciclada é
  medida de novo. Um template com 13 TextBlocks levava 3,1 ms e 273 KB por evento; o desenho direto leva 0,7 ms e
  39,5 KB, abaixo da lista de strings anterior (0,93 ms, 44,7 KB). Runs dentro de um TextBlock custam ainda mais.
  O log, de baixa frequência, pode usar TextBlocks.
- Itens de lista guardam só o evento; os textos são criados quando a linha aparece, e o texto completo (`ToString()`)
  só quando o tooltip abre. Bindings de template em `OneTime`. Virtualização Recycling e altura fixa de linha.
- Strings repetidas vêm de tabelas (`Theme.Numbers`, notas, contagens), e não são criadas a cada evento.
- Estilos de hover e pressed ficam dentro dos templates (`TargetName`), para não sobrescrever valores definidos em
  código.

## Mecanismo

O app não tem `Application`: cada perfil abre uma janela numa thread STA própria. Por isso
`Theme.CreateResources()` faz o parse do XAML gerado a partir dos tokens a cada janela, com
`Resources = CreateResources()` no construtor. Templates pertencem à thread que os cria; os brushes congelados são
compartilhados. `Theme.UseDarkTitleBar(window)` escurece a barra de título pelo DWM.
