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
| `Warn` | `#E8B23A` | rejeição por tempo (debounce, lane gate, no release), DRY RUN, não salvo |
| `Rec` | `#E5484D` | gravação de sessão |
| `OutputOn` / `OutputOnFg` | `#2FB36A` / `#0B1A10` | botão OUTPUT ligado e faixa de 2 px no topo |
| `OutputOff` / `OutputOffLine` / `OutputOffFg` | `#2A1D1F` / `#5A2A2C` / `#E9A9A7` | OUTPUT desligado, fundo do Delete em hover |
| `Bronze` | `#8A7443` | contorno dos pratos |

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
| `Btn(..., variant: "Primary")` | Ação principal com accent. Hoje só o Save com alterações. |
| `Btn(..., variant: "Ghost")` | Ações discretas em linhas: + Add note, Re-learn, Hold −/+. |
| `Btn(..., variant: "Danger")` | Ghost que fica vermelho apenas no hover (Delete). |
| Aba (`RadioButton`, estilo `Tab`) | Texto com sublinhado accent de 2 px. Navegação entre páginas. |
| `Combo(width)` | Campo plano; popup em `Surface1`; item selecionado em accent. |
| `TextBox` | Borda `Divider`, borda accent no foco. Uma borda `Bad` atribuída em código sinaliza valor inválido. |
| `Slider` | Trilha de 4 px, preenchimento `Muted`, thumb claro que fica accent no hover ou ao arrastar. |
| `ScrollBar` | 10 px, sem setas. |
| Grupo de lane | `Surface1`, raio 4, faixa da lane de 3 px à esquerda. Borda accent de 1 px durante o learn. |
| Linha de nota | Grid de 3 colunas, nesta ordem visual (que também é a ordem do Tab): nota em mono (`036 C2`, 70 px); um WrapPanel com o bloco ao vivo (meter, valor e veredito, 290 px) e o bloco de parâmetros (Min velocity com rótulo de 80 px e Debounce com rótulo de 64 px, slider de 96 e caixa de 40); Re-learn e Delete no fim. As larguras fixas alinham as colunas entre linhas e lanes. Fica tudo em uma linha a partir de cerca de 1040 px; abaixo disso, os parâmetros passam para a segunda linha, sob o meter. O valor YARG aparece como coluna a partir de 1300 px e, abaixo disso, no tooltip de Min velocity. |
| Estado sem batida | O valor mostra `—` e o veredito mostra `no hit yet`, ambos em `Muted` peso 400. Na primeira batida ganham a cor do resultado e passam a SemiBold. |
| Meter | 120 × 6 px. Fora de batida o preenchimento é `Muted`. Numa batida ganha a cor do resultado e esmaece em 400 ms. O marcador accent de 2 px é o Min velocity. |
| Badges de estado | DRY RUN (contorno `Warn`), ● REC (`Rec`), ● Unsaved (`Warn`). Ficam à direita da barra de transporte. |
| Lista com cauda (`TailList`) | ListBox virtualizada (Recycling, rolagem por item, sem barra horizontal) com limite de linhas. Segue as novas linhas só quando o usuário está no fim; rolado para cima, cada remoção da linha mais antiga desloca o offset em uma linha, e a linha lida não se move até ser removida. Ao redimensionar enquanto segue, continua no fim. Home, End e Ctrl+End funcionam como no ListBox. Usada no Monitor (500) e no log (300). |
| Foco em linha de lista | `RowFocus`: contorno accent de 1 px, raio 2, desenhado dentro da linha. Seleção em `Surface3`, hover em `Surface1`. |

## Estrutura da janela

Faixa OUTPUT de 2 px, depois a barra de transporte e as abas. A página ocupa o centro e a barra de status fica
embaixo.

- **Barra de transporte.** Os grupos não se quebram por dentro: `[OUTPUT] Hold − n ms +` | `Profile [..] grupo` |
  `MIDI [dispositivo][canal] ● estado`. À direita ficam os badges e o Save. Em janela estreita os grupos passam
  para uma segunda linha.
- **Barra de status.** Última linha de log à esquerda, com reticências e o texto inteiro no tooltip; ela sempre fica com pelo menos 240 px. À direita, o resumo `N messages · N hits · N send failures · <latência>` com os contadores reais (`Received`, `Hits`, `SendFailures`) e `LatencyText()` sem conversão. As falhas ficam em `Bad` quando passam de zero. As rejeições não são somadas: uma nota pode atingir duas lanes e seria contada duas vezes. O tooltip mostra `Stats.ToString()` completo. Com contadores na casa dos milhões, a 800 px o fim da latência pode ser cortado; o tooltip continua completo.
- **Mapping.** A bateria fica no topo, com altura máxima de 210 px (260 px a partir de 1300 px de largura) e nunca mais que 30% da altura da janela. Assim janelas baixas ou escala alta de exibição mantêm espaço para as lanes.
- **Bateria.** Peça mapeada: contorno sólido (`DividerStrong`; bronze nos pratos), nome em `Fg` e lanes com um ponto colorido. Peça sem mapeamento: contorno tracejado 4/3, nome em `Fg2` e o texto `not mapped`, com opacidade cheia. Numa batida, o preenchimento brilha e o contorno assume a cor do resultado; os dois voltam ao normal em 400 ms. "Other" nunca fica tracejada, porque é onde aparecem as notas desconhecidas.
- **Páginas sem título.** Monitor e Diagnostics começam por uma barra de 40 px com as ações; a aba já nomeia a página.
- **Monitor.** Barra: `[Pause] [Clear]` e `N / 500 messages` em `Muted`; à direita `● Live` (`Good`) ou o badge `PAUSED · N not shown` (`Warn` sobre `#2E2614`). Em pausa o botão vira `Resume` (Primary). A pausa continua descartando e contando as mensagens. Estado vazio centralizado em `Muted`: `No MIDI messages yet. Hit a pad.`; em pausa: `Paused. New messages are not kept until you resume.`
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
  | `Bad` | `SendInput failed for `…; `Cannot open MIDI device '`…; `MIDI error message 0x`… |
  | `Warn` | `MIDI device '`… `' disconnected.`; `Waiting for a MIDI input matching '`…; `CONFLICT `… ` still down, hold extended`; `Global hotkey `… ` Use Enter in this window.` |
  | `Muted` | trace detalhado: `DOWN `…, `UP   `…, `note nnn vel `… |
  | `Fg` | todo o resto, inclusive mensagens desconhecidas |

  Mensagem nova no código: acrescente o prefixo à tabela e ao teste do harness, ou ela fica neutra.
- **Teclado.** O Tab segue a ordem visual: OUTPUT, Hold − e +, Profile, dispositivo, canal, Save, as abas (uma única parada; as setas trocam de aba e Espaço seleciona), depois Key, + Add note, sliders, caixas, Re-learn e Delete. Todo controle sem texto visível recebe `AutomationProperties.Name`, com o número da nota quando se repete entre linhas. No Monitor, depois das abas: Pause, Clear e a lista; no Diagnostics: Record, Open sessions folder, Reset counters e o log. Nas listas, setas, Home, End e Ctrl+End movem o foco de linha. Contadores não recebem foco, mas têm nome de automação.

## Regras de desempenho

- Nenhum `Effect` (sombra, blur) e nenhuma animação nova. O único movimento é o fade de 400 ms de meter e
  bateria.
- O `Tick` de 16 ms só altera a interface quando o valor muda (veja os campos `_shown*` em `MappingWindow`). Brushes
  são estáticos e congelados; strings de velocity vêm de uma tabela fixa.
- O layout muda em `SizeChanged`, nunca no `Tick`.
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
