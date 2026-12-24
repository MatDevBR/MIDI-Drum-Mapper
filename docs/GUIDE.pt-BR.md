# Guia de uso

[English](GUIDE.md) · **Português (Brasil)** · [Voltar ao README](../README.pt-BR.md)

- [Configurar a bateria](#configurar-a-bateria)
- [Configurar o jogo](#configurar-o-jogo)
- [Qual pad toca em qual lane](#qual-pad-toca-em-qual-lane)
- [Star Power e Overdrive](#star-power-e-overdrive)
- [Perfis e baterias](#perfis-e-baterias)
- [A janela principal](#a-janela-principal)
- [Ajuste fino](#ajuste-fino)
- [Solução de problemas](#solução-de-problemas)
- [Idioma](#idioma)
- [Seus arquivos](#seus-arquivos)
- [Conferir, atualizar ou desinstalar](#conferir-atualizar-ou-desinstalar)
- [Linha de comando](#linha-de-comando)
- [Gerar os pacotes da release](#gerar-os-pacotes-da-release)

## Configurar a bateria

Na primeira vez que você abre o programa, começa uma configuração de três passos.

### 1. Bateria

Conecte a bateria pelo USB e bata em qualquer pad. O programa escolhe a entrada MIDI que recebeu a batida e o canal dela. Se a
bateria não aparecer, a tela mostra o que conferir.

Você também pode trazer a bateria que já usa no YARG (**Importar do YARG…**, de um arquivo `.yargbinds`) ou escolher
**Conectar a bateria depois**.

<img src="images/pt-BR/setup-kit.png" width="560" alt="Passo 1: as entradas MIDI, com a que recebeu a batida selecionada">

### 2. Jogo

Escolha a série do jogo e o número de lanes de bateria que aparece nele. Estas são as teclas padrão:

| Modo | Vermelho | Amarelo | Azul | Laranja | Verde | Bumbo | Especial |
|---|---|---|---|---|---|---|---|
| Guitar Hero — 5 Lanes | D | F | J | K | L | Espaço | Star Power: Backspace |
| Guitar Hero — 4 Lanes | D | F | J | | K | Espaço | Star Power: Backspace |
| Rock Band — 4 Lanes | D | F | J | | K | Espaço | Overdrive: Backspace |

Se o seu jogo usa outras teclas, clique na caixa da tecla e aperte a nova. **Restaurar padrão** volta às da tabela.
**Criar e testar pads** salva a bateria e o perfil.

Para um jogo que não é Guitar Hero nem Rock Band, escolha o modo com o mesmo número de lanes e ajuste as teclas.

### 3. Testar pads

A janela principal abre com o teste no alto. Se alguma lane ainda não tem notas, **Aceitar … sugestões** preenche todas de uma vez.
A sugestão vem das notas que a sua bateria já usa (`DA SUA BATERIA`) ou, sem elas, das notas padrão de bateria do MIDI
(`SUGESTÃO GM`). Cada bateria é diferente, então confira batendo em cada pad.

A lane ganha um ✓ quando uma batida chega nela. A saída fica desligada durante o teste. Clique em **Salvar e concluir** quando
terminar ou em **Concluir depois** para continuar na próxima vez que abrir esse perfil.

## Configurar o jogo

O MIDI Drum Mapper envia teclas. O jogo nunca vê a sua bateria, só um teclado, então ele precisa estar configurado para tocar a
bateria pelo teclado. Você faz isso uma vez em cada jogo.

Estes passos são para os ports recompilados com os quais o programa foi testado. Os launchers não são todos iguais na aparência,
mas as opções têm os mesmos nomes. Eles não têm versão em português, por isso os nomes aparecem aqui em inglês. Faça isso antes
de abrir o jogo: o launcher salva cada mudança na hora e aplica quando você aperta **Play**.

### Guitar Hero

Para [Warriors of Rock](https://github.com/ElGuslml/GHWoR-Ultimate-Edition),
[Guitar Hero 5](https://github.com/ElGuslml/GH5Recomp) e [Metallica](https://github.com/ElGuslml/GHMetalRecomp):

1. Abra o launcher do jogo e vá em **Controls**.
2. Selecione **Keyboard and mouse**.
3. Ligue **Play with keyboard and mouse**. O launcher marca essa opção como "Experimental". Isso é normal.
4. Em **Instrument**, escolha **Drums**. A opção **Drum kit** aparece.
5. Em **Drum kit**, escolha o número de lanes do seu perfil, como na [tabela abaixo](#quais-modos-combinam).
6. [Confira as teclas](#conferir-as-teclas).

![Animação do launcher do Warriors of Rock: abrir Controls, ligar Play with keyboard and mouse, escolher Drums em Instrument e cinco ou quatro lanes em Drum kit](images/launcher-setup.gif)

Este é o launcher do Warriors of Rock. Os outros são um pouco diferentes.

### Rock Band 2

No [Rock Band 2](https://github.com/ElGuslml/RB2Recomp), siga os passos 1 a 4 acima e confira as teclas. Não procure a opção
**Drum kit**, porque ela não existe ali: o jogo sempre tem quatro lanes de bateria.

### Quais modos combinam

| Jogo | Modo no MIDI Drum Mapper | **Drum kit** no launcher |
|---|---|---|
| Guitar Hero: Warriors of Rock, 5 e Metallica | Guitar Hero — 5 Lanes | **5 lanes · Guitar Hero** |
| Guitar Hero: Warriors of Rock, 5 e Metallica | Guitar Hero — 4 Lanes | **4 lanes · Rock Band** |
| Rock Band 2 | Rock Band — 4 Lanes | Não tem essa opção |

Em um Guitar Hero, **4 lanes · Rock Band** é só o nome que o launcher dá para quatro lanes. Use com **Guitar Hero — 4 Lanes**.

### Conferir as teclas

As teclas padrão de bateria dos launchers são as mesmas [teclas padrão do programa](#2-jogo). Se você nunca mudou nenhuma das
duas, elas já combinam.

Se forem diferentes, mude um dos lados. No programa, clique na tecla da lane em **Mapeamento** e aperte a nova. No launcher,
escolha o pad na lista de **Keyboard and mouse** e aperte a nova tecla.

### Outros jogos

Procure nas configurações de controle do jogo um jeito de tocar a bateria pelo teclado. Se não houver, este programa não resolve
para esse jogo. Se houver, use o modo com o mesmo número de lanes e deixe as teclas iguais.

### Jogar

1. Aperte **Play** no launcher e clique no jogo.
2. Aperte **Ctrl+Shift+F12** para ligar a saída. Funciona de dentro do jogo, e apertar de novo desliga.
3. Escolha uma música. Nos menus desses ports, as setas movem, a tecla da lane verde confirma e a da lane vermelha volta.

## Qual pad toca em qual lane

Esta é a disposição sugerida. Você pode mudar tudo em **Mapeamento**.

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

Para adicionar uma nota a uma lane, clique em **+** nela e bata no pad. Se o pad já toca outra lane, o programa pergunta se deve
mover (**Mover para …**) ou tocar as duas (**Ligar também a …**).

## Star Power e Overdrive

- **Guitar Hero — 5 Lanes:** bata nos pratos amarelo e laranja juntos, por exemplo o chimbal e o ataque. Não precisa configurar
  nada. Isso já foi testado em um jogo.
- **Com um pad ou pedal só para isso:** a tecla já vem pronta (Backspace), mas nenhum pad vem ligado a ela. Em **Mapeamento**, vá até
  a última linha, clique em **+** e bata no pad ou pedal escolhido. Isso ainda não foi testado em um jogo.

## Perfis e baterias

- A **bateria** guarda o que é físico: a entrada MIDI, o canal e, para cada pad, as notas, a força mínima e o debounce.
- O **perfil** guarda o que é do jogo: o modo, a tecla de cada lane e o hold. Vários perfis podem usar a mesma bateria.
- As notas de 5 lanes e de 4 lanes são separadas, então ajustar um perfil de 4 lanes não muda o de 5. O bumbo, os pads, a entrada
  MIDI e o canal valem para todos. Quando uma mudança também afeta outros perfis, o programa diz quais (`também em …`).
- Para jogar em outro modo, crie outro perfil com **Novo perfil…**. A bateria continua a mesma.

O menu `⋯` ao lado do perfil tem **Novo perfil…**, **Nova bateria…**, **Duplicar…**, **Renomear…**, **Abrir…** e
**Language / Idioma**. Nenhum deles sobrescreve um arquivo existente.

## A janela principal

O ícone **ⓘ** ao lado de um ajuste explica o que ele faz e quando mudar. Passe o mouse, clique ou use Tab.

- **SAÍDA DESLIGADA / LIGADA:** as teclas só são enviadas com a saída ligada. Ela sempre começa desligada, e desligar solta todas as
  teclas.
- **Hold − / +:** quanto tempo cada tecla fica apertada. Você pode mudar com o jogo rodando.

### Mapeamento

O desenho acende a cada batida. **SINAL** mostra a última: nota, pad, resultado e tecla. À direita ficam as lanes do jogo e suas
teclas. Cada linha abaixo é uma nota, com a força da última batida, **Força mínima**, **Debounce** e **Trocar**, que substitui a
nota pela do próximo pad em que você bater.

![Tela Mapeamento: a bateria, a última batida e a tecla que cada lane envia para o jogo](images/pt-BR/mapping.png)

### Monitor

As últimas 500 mensagens MIDI e o que aconteceu com cada uma: `BATIDA → F`, `fraca`, `debounce`, `soltou`.

![Monitor: lista de mensagens MIDI com a lane, o resultado e a tecla](images/pt-BR/monitor.png)

### Diagnóstico

Contadores de batidas, batidas ignoradas e falhas de envio, o tempo entre a batida e a tecla e um log. **Gravar sessão** salva cada
mensagem em um arquivo CSV na pasta de sessões. É o melhor anexo para relatar um problema que aconteceu jogando.

![Diagnóstico: contadores, latência e o log](images/pt-BR/diagnostics.png)

### Apoiar o projeto

Mostra como apoiar o projeto pelo [GitHub Sponsors](https://github.com/sponsors/MatDevBR). O programa é gratuito e completo de
qualquer forma, e essa tela nunca abre sozinha.

## Ajuste fino

| O que acontece | O que mudar |
|---|---|
| Um pad dispara quando você bate no vizinho | Aumente a **Força mínima** do pad que dispara sem querer |
| Batidas leves não contam | Diminua a **Força mínima** |
| Uma batida conta duas vezes | Aumente o **Debounce** |
| Batidas rápidas no mesmo pad se perdem | Diminua o **Debounce** e o **Hold** |
| O programa mostra todas as batidas, mas o jogo perde algumas | Aumente o **Hold** |

- O **Hold** precisa durar pelo menos um quadro do jogo, senão o jogo pode não ver a tecla: 17 ms a 60 FPS, 7 ms a 144 FPS. Deixe
  menor ou igual ao debounce para duas batidas no mesmo pad não se sobreporem. Comece com 25 ms.
- A **Força mínima** começa em 20 nas notas novas, na escala de 1 a 127 do MIDI. A barra de cada linha mostra a última batida e
  marca o mínimo.
- O **Debounce** começa em 25 ms nas notas novas.
- **Bloqueio da lane:** duas notas da mesma lane com menos de 5 ms entre elas contam como uma batida, como no YARG. O
  programa não tem um controle para isso.
- Notas importadas do YARG mantêm os valores do YARG. O YARG guarda a força mínima como fração (`0,2834646` = 36/127) e compara em
  precisão simples, então esse valor pede força **37**. O MIDI Drum Mapper faz igual. Notas que usam os modos de debounce `Release` ou
  `PressAndRelease` do YARG ainda não são aceitas.

## Solução de problemas

- **A bateria não aparece ou aparece como em uso.** Confira o cabo USB e se a bateria está ligada. Feche o YARG, programas de
  música e qualquer outro que use a bateria: o Windows pode dar uma entrada MIDI a um programa só.
- **Os pads acendem no programa, mas nada acontece no jogo.** Confira, nesta ordem:
  1. A saída está ligada: o botão no alto à esquerda mostra **SAÍDA LIGADA**.
  2. A janela do jogo está na frente. Clique nela.
  3. O teclado está ligado no launcher do jogo: **Controls**, **Keyboard and mouse**, **Play with keyboard and mouse**.
  4. **Instrument** está em **Drums** nessa mesma página.
  5. No Guitar Hero, **Drum kit** tem [o mesmo número de lanes](#quais-modos-combinam) do seu perfil.
  6. [As teclas são as mesmas](#conferir-as-teclas) no programa e no launcher.
  7. Se o jogo roda como administrador, o MIDI Drum Mapper também. Senão, **Falhas de envio** aumenta no Diagnóstico.

  Se você mudou algo no launcher, feche o jogo e aperte **Play** de novo.
- **A cor errada toca, ou o jogo mostra outro número de lanes.** As lanes do launcher e do seu perfil
  [não combinam](#quais-modos-combinam): com as teclas padrão, K é laranja em cinco lanes e verde em quatro. Se você escolheu
  cinco lanes e o jogo ainda mostra quatro, atualize o jogo: versões antigas desses ports tinham esse problema. No Warriors of
  Rock, músicas personalizadas feitas para quatro lanes sempre mostram quatro.
- **Funciona no Bloco de Notas, mas não no jogo.** Alguns jogos ignoram teclas simuladas. O programa não contorna anti-cheat nem
  proteção de entrada.
- **Ctrl+Shift+F12 não faz nada.** Outro programa pode estar usando esse atalho. Clique em **SAÍDA DESLIGADA** no programa e depois
  no jogo.
- **Uma tecla ficou presa.** Pode acontecer se o programa for encerrado pelo Gerenciador de Tarefas. Aperte essa tecla uma vez no
  teclado.
- **Uma janela preta pisca quando o programa abre.** Isso é esperado.
- **A latência mostrada parece menor do que a que você sente.** Ela é só a do programa. O módulo da bateria, o USB e o jogo somam a
  deles.

## Idioma

O instalador pergunta o idioma no começo, e o programa abre nele. A versão portátil começa no idioma do Windows: português se o
Windows estiver em português, inglês nos outros casos. Para trocar depois, use **Language / Idioma** no menu `⋯`. A troca vale na
próxima vez que você abrir o programa.

## Seus arquivos

| Versão | Onde |
|---|---|
| Instalada | `Documentos\MIDI Drum Mapper\`, em `drums\`, `profiles\` e `sessions\` |
| Portátil | `Data\`, ao lado do `MidiDrumMapper.exe`. Nada vai para Documentos. |

Se o Windows bloquear a gravação em Documentos, a versão instalada usa `%LocalAppData%\MidiDrumMapper\` e avisa. Se você apagar o
`portable.txt` da pasta portátil, o programa usa Documentos, como a versão instalada.

## Conferir, atualizar ou desinstalar

### Conferir o download

Cada release inclui um `SHA256SUMS.txt`. No PowerShell, rode o comando abaixo no arquivo baixado e compare o resultado com a linha
dele naquele arquivo:

```powershell
Get-FileHash .\MIDI-Drum-Mapper-<versão>-setup-win-x64.exe
```

### Atualizar

A versão 0.1.0 não se atualiza sozinha. Atualize à mão uma vez, como explicado [abaixo](#atualizar-à-mão).

Quando há uma versão nova, um botão com o número dela aparece ao lado de **Apoiar o projeto**. Ele abre uma janela com as novidades.
Nada é baixado ou instalado até você clicar em **Atualizar** e depois em **Instalar e reabrir**. Dá para continuar tocando durante o
download, mas a instalação espera a saída estar desligada e nenhuma sessão estar sendo gravada.

O programa fecha, atualiza e abre de novo. Suas baterias, perfis, sessões e configurações continuam como estavam.

- **Instalada para todos os usuários:** o Windows pede permissão e mostra o editor como desconhecido.
- **Portátil:** o programa troca os próprios arquivos e nunca move a pasta `Data\`. Se a versão nova fechar antes de mostrar a janela,
  a antiga volta.
- **Compilada do código-fonte:** o programa só mostra a página de download.

**Procura por versões novas.** O programa verifica alguns segundos depois de abrir e a cada 12 horas, nunca com a saída ligada nem
durante uma gravação. Para verificar na hora, ou desligar isso, use `⋯` > **Atualizações…**.

**O que é enviado.** O programa pede ao GitHub a lista pública de versões deste projeto. Como em qualquer download, o GitHub vê o seu
endereço IP, e o pedido leva a versão do programa. Nada sobre seus perfis, configurações ou uso é enviado.

**Como a atualização é conferida.** O programa só se conecta ao GitHub, por HTTPS. O SHA-256 mostra que o arquivo chegou inteiro. Para
confirmar que ele vem deste projeto, a lista de hashes é assinada com uma chave própria do projeto, e o programa recusa qualquer outra
coisa. Isso não é uma assinatura digital do Windows, que não conhece essa chave. O Windows também não mostra o aviso de "arquivo baixado
da internet" para o que o próprio programa baixa, então é essa conferência que protege você. O antivírus continua funcionando
normalmente.

#### Atualizar à mão

Baixe a versão nova na [página da versão mais recente](https://github.com/MatDevBR/MIDI-Drum-Mapper/releases/latest).

- **Instalada:** rode o instalador novo por cima da versão antiga. Ele fecha o programa, se estiver aberto, e mantém seus perfis. Se
  o programa perguntar se deve salvar, responda para o instalador continuar.
- **Portátil:** extraia a versão nova e copie para ela a pasta `Data\` da antiga.

#### Se a atualização da versão portátil for interrompida

Se o computador desligou durante a atualização e o programa não abre, copie os arquivos de `Data\updates\backup` para a pasta do
`MidiDrumMapper.exe`. Se essa pasta não existir, atualize à mão. Os seus arquivos em `Data\` não são afetados.

### Desinstalar

- **Instalada:** use Aplicativos instalados, nas Configurações do Windows. As baterias, os perfis e as sessões ficam em
  `Documentos\MIDI Drum Mapper\`; apague essa pasta se não quiser mais.
- **Portátil:** apague a pasta.

## Linha de comando

A linha de comando é só em inglês.

```powershell
# Listar as entradas MIDI
MidiDrumMapper.exe --list

# Mostrar as mensagens MIDI cruas, sem enviar nada
MidiDrumMapper.exe --monitor --device "Electronic Drums"

# Criar uma bateria a partir de um export do YARG (nunca sobrescreve um arquivo existente)
MidiDrumMapper.exe --import kit.yargbinds --out drums/kit.json --device "Electronic Drums" --channel 10

# Abrir um perfil sem enviar nenhuma tecla; cada resultado é mostrado
MidiDrumMapper.exe --profile profiles/game.json --dry-run
```

Com `--profile` você também pode usar:

- `--console`: roda no terminal em vez da janela. Enter liga ou desliga a saída, `V` registra cada batida, `S` mostra as
  estatísticas, `+`/`-` mudam o hold e `Q` sai.
- `--record ARQUIVO.csv`: começa a gravar assim que o programa abre. Há uma linha por mensagem
  (`time_ms,channel,type,note,velocity,actions,results,keys,output`).

A partir do código-fonte, troque `MidiDrumMapper.exe` por `dotnet run --project src/MidiDrumMapper -c Release --`.

## Gerar os pacotes da release

Isto cria o instalador, o ZIP portátil e o `SHA256SUMS.txt` em `artifacts\`, mais a assinatura dele se você tiver a chave do
projeto ([como as versões são publicadas](RELEASING.md), em inglês). Além do SDK do .NET 8, você precisa do
[Inno Setup 7](https://jrsoftware.org/isinfo.php):

```powershell
winget install --id JRSoftware.InnoSetup.7 -e
powershell -ExecutionPolicy Bypass -File build\release.ps1
```

A versão vem só do `<Version>` em `src/MidiDrumMapper/MidiDrumMapper.csproj`. O script roda os testes antes e para se algum falhar.

Os testes usam os arquivos de exemplo de `tests/MidiDrumMapper.Tests/Fixtures`, incluindo uma exportação do YARG, e conferem que ela nunca é alterada. Sessões
gravadas podem ser reproduzidas em testes com `SessionRecord.ReadNotes`.
