# MIDI Drum Mapper

Toque jogos de ritmo que só aceitam teclado usando uma bateria eletrônica MIDI.
Cada batida no pad vira um toque curto de tecla, com o mesmo filtro de força (velocity) e de batida dupla
(debounce) do YARG. As configurações podem ser importadas de um arquivo `.yargbinds` do YARG.

Primeiro jogo suportado: **Guitar Hero: Warriors of Rock** (GHWoRRecomp 1.2.0 / GHWoR: Ultimate Edition), bateria no
teclado. Só Windows.

![Tela principal](docs/images/mapping.png)

## O que ele resolve

| Problema dos conversores MIDI → teclado comuns | Aqui |
|---|---|
| Cada batida manda "apertou" e "soltou", e os dois viram tecla | Só a batida aperta a tecla; o "soltou" é ignorado |
| Batidas fracas e fantasmas disparam notas | Força mínima por pad, importada do YARG |
| A vibração do pad dispara duas vezes | Debounce por pad (modo "Press" do YARG) e o bloqueio de 5 ms por lane do YARG |
| Batidas rápidas se perdem | Nenhuma espera no caminho do MIDI; cada tecla é solta pelo seu próprio timer |
| Não dá para ajustar quanto tempo a tecla fica apertada | **Hold** por perfil, ajustável com o jogo rodando |

## Como usar

1. **Gerar o programa** (precisa do [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) só para gerar):

   ```powershell
   dotnet publish src/MidiDrumMapper -p:PublishProfile=win-x64
   ```

   Isso cria `publish\MidiDrumMapper.exe`, um arquivo único (~70 MB) que roda sem instalar nada.
2. **Abrir**: dois cliques no `MidiDrumMapper.exe`. Na primeira vez ele pede um perfil de jogo (por exemplo
   `profiles\ghwor-5lane.json`). Das próximas vezes abre direto o último perfil usado.
3. **Conferir a bateria**: em **MIDI**, escolha o seu módulo (por exemplo `DDRUM`) e o canal (bateria = canal 10).
   Bata nos pads: as peças do desenho acendem e as linhas das lanes mostram **HIT**.
4. **Ligar a saída**: clique em **OUTPUT OFF** (vira **OUTPUT ON**) ou aperte **Ctrl+Shift+F12**. O atalho funciona
   de qualquer janela, inclusive de dentro do jogo. A saída sempre começa desligada.
5. **Jogar**: abra o jogo e deixe a janela dele em foco. As teclas vão para a janela que estiver em foco.

## A tela

### Barra de cima (vale para todas as páginas)

- **Profile**: troca entre os perfis da mesma pasta (5 lanes / 4 lanes). Ao lado aparece o grupo do perfil.
- **MIDI** e canal: o módulo de bateria e o canal (`All` = todos). A bolinha verde diz se ele está conectado.
- **OUTPUT ON/OFF**: as teclas só são enviadas com ele ligado. Desligar solta todas as teclas.
- **Hold − / +**: quanto tempo cada tecla fica apertada.
- **Save**: grava a bateria (`drums/ddrum.json`) e o perfil. As mudanças já valem antes de salvar; ao fechar com
  mudanças não salvas, ele pergunta.
- **● REC** (vermelho): aparece enquanto uma sessão está sendo gravada (ver Diagnostics).
- No rodapé: à esquerda, a última mensagem do programa; à direita, os contadores resumidos (o detalhe fica no
  Diagnostics).

### Mapping

![Mapping](docs/images/mapping.png)

**Last MIDI**: a última batida recebida, a nota e para onde ela foi.

**Desenho da bateria**: cada peça mostra a lane e a tecla em que está mapeada (por exemplo `RED DRUM · D`) e a última
nota e força recebidas. A peça acende a cada batida:

- na cor da lane quando virou tecla (HIT);
- em vermelho quando a batida foi descartada (fraca, debounce…);
- em cinza quando a nota não está mapeada.

Peças sem nota mapeada aparecem tracejadas, com "not mapped".

As peças são reconhecidas pelas notas padrão General MIDI (38 caixa, 42/46 chimbal, 44 pedal do chimbal, 49 ataque,
51 condução, 48/50 e 45/47 tons, 41/43 surdo, 36 bumbo). Qualquer outra nota acende **Other**.

**Lanes**: um bloco por lane do perfil (mais o bumbo), com a cor da lane na borda, como a tela de bindings do YARG.
Cada nota da lane é uma linha.

- **Key**: a tecla que a lane aperta (`A`-`Z`, `Space`, `Backspace`, `D0`-`D9`, `F1`…). Vazio = nenhuma tecla.
- **+ Add note**: o próximo pad que você bater entra na lane. **Re-learn** troca a nota do mesmo jeito.
  **Delete** remove a nota. Esc cancela.
- **Força da última batida**: a barra mostra a força; a marca é o mínimo. Ao lado, o que o programa fez: **HIT**
  (verde), `weak: 28 < 35` (fraca, em vermelho) ou, em amarelo, `debounce`, `lane gate (5 ms)`,
  `no release since last hit`. Antes da primeira batida aparece `no hit yet`.
- **Min velocity** (1-127): força mínima para a batida contar. Ao lado, o valor original do YARG.
- **Debounce (ms)**: tempo em que uma segunda batida no mesmo pad é ignorada.

### Monitor

![Monitor](docs/images/monitor.png)

Lista as últimas 500 mensagens MIDI: tempo, canal, tipo, nota, força e o resultado de cada lane, com a tecla enviada
(`HIT → F`, verde), ou o motivo do descarte (`too weak` em vermelho; `debounce`, `lane gate`, `no release` em
amarelo), ou `release` (o "soltou" do pad, que não aperta nada). A lista acompanha as mensagens novas só enquanto
você está no fim dela; rolando para cima, as linhas ficam paradas. **Pause** congela a lista e conta quantas chegaram
enquanto isso. **Clear** limpa.

### Diagnostics

![Diagnostics](docs/images/diagnostics.png)

- **Contadores**: mensagens MIDI, hits, releases, descartes por motivo (fraca, debounce, lane gate, sem release),
  notas não mapeadas, teclas apertadas/soltas, conflitos de tecla e falhas de envio. Falha de envio fica vermelha e
  avisa para rodar como administrador se o jogo estiver como administrador.
- **MIDI → key latency**: tempo médio e máximo entre a batida chegar e a tecla ser enviada (só com a saída ligada).
- **● Record session**: grava cada mensagem MIDI e o resultado em `sessions/<data-hora>.csv`. Útil para mostrar um
  problema que aconteceu jogando.
- **Open sessions folder**: abre a pasta das gravações.
- **Reset counters**: zera os contadores.
- **Log**: as mensagens do programa (dispositivo aberto/fechado, hold alterado, falhas, saves).

## Arquivos

- **Bateria** (`drums/ddrum.json`): a bateria física, configurada uma vez e usada por todos os jogos. Nome do
  dispositivo (pode ser só parte do nome), canal MIDI e, para cada lane, as notas com força mínima e debounce.
- **Perfil de jogo** (`profiles/ghwor-5lane.json`, `profiles/ghwor-4lane.json`): qual bateria usar, o grupo de lanes,
  o hold e a tecla de cada lane.

Teclas padrão do GHWoR:

| Perfil | Vermelho | Amarelo | Azul | Laranja | Verde | Bumbo |
|---|---|---|---|---|---|---|
| 5 lanes | D | F | J | K | L | Space |
| 4 lanes | D | F | J | — | K | Space |

Star Power ainda não está mapeado.

## Dicas de ajuste

- **Hold** precisa durar pelo menos um quadro do jogo, senão o jogo pode não ver a tecla: 17 ms a 60 FPS, 7 ms a
  144 FPS. Deixe menor ou igual ao debounce (25 ms) para duas batidas no mesmo pad não se sobreporem. Comece com 25 ms.
- **Força mínima**: o YARG guarda o limite como fração (`0,2834646` = 36/127) e compara em precisão simples, então
  esse valor pede força **37**. O programa faz igual: o que conta no YARG conta aqui.

## Limites e avisos

- Nem todo jogo aceita teclado simulado. Funcionar no Bloco de Notas não garante que funciona no jogo.
- Se o jogo roda como administrador, rode o MIDI Drum Mapper como administrador também (o Windows bloqueia teclas
  vindas de um programa com menos permissão; o Diagnostics mostra isso em **Send failures**).
- As teclas vão para a janela em foco, qualquer que seja.
- O programa não contorna anti-cheat nem proteção de entrada, e nunca vai. Use onde teclado simulado é permitido.
- A latência medida é só a do programa. USB, módulo da bateria e o próprio jogo somam mais. Não é zero.
- Se o processo for morto pelo Gerenciador de Tarefas, uma tecla pode ficar presa até você apertá-la uma vez.

## Avançado

### Compilar e testar

```powershell
dotnet build MidiDrumMapper.sln -c Release
dotnet test MidiDrumMapper.sln
```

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

MIT (ver `LICENSE`). Usa [NAudio](https://github.com/naudio/NAudio) (MS-PL). O YARG (LGPL-3.0) foi estudado só pelo
comportamento; nenhum código do YARG está incluído.
