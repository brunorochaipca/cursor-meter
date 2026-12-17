# Windows e Start11

A edição Island foi pensada para o Windows 11 com o Start11 v3, da Stardock. O Start11 v3 trouxe as "ilhas" da barra de tarefas: em vez de uma faixa de lado a lado, a barra passa a blocos arredondados, como num dock. O CursorMeter replica esse conceito e apresenta-se como mais uma ilha, com o mesmo aspeto das que o Start11 desenha.

![A ilha do CursorMeter ao lado das ilhas do Start11 v3, no Windows 11](../assets/taskbar.png)

## A configuração pensada

No Start11 v3, ativa as ilhas da barra de tarefas (Taskbar Islands) e usa o alinhamento **tudo ao centro**: o botão Iniciar e os ícones juntos numa ilha ao centro, e a área de notificação noutra, à direita. O espaço livre à esquerda fica para o CursorMeter, que ocupa o **canto esquerdo** como uma ilha própria e fica sempre fixo ali.

```
┌──────────────┐      ┌───────────────────────┐      ┌──────────────┐
│  CursorMeter │      │  Iniciar e ícones     │      │ Notificações │
└──────────────┘      └───────────────────────┘      └──────────────┘
  canto esquerdo           ao centro                    à direita
```

A ilha:

- **Encaixa sozinha.** A aplicação lê a forma que o Start11 dá à barra de tarefas (a região da janela) e deduz onde estão as ilhas, a altura e o raio dos cantos. Não usa valores fixos para o zoom ou a resolução, por isso acompanha o zoom de cada monitor. A margem à esquerda é igual à que a ilha da direita tem à direita.
- **Usa as cores do Start11.** O preenchimento, a cor e a espessura do contorno (1, 1,25, 1,5 ou 2 px) vêm das definições da barra de tarefas do Start11. Se as mudares, a ilha acompanha em poucos segundos. O contorno é suavizado e misturado com o fundo, como o do Start11.
- **Fica sempre visível.** A ilha não é tapada ao abrir o menu Iniciar do Start11, ao clicar num ícone da barra ou com uma janela maximizada. Só a Vista de Tarefas (Win+Tab) a tapa, como a qualquer outra janela, e volta logo ao fechar.
- **Fica fixa.** Não se arrasta. Clique abre o resumo, junto à ilha. Botão direito: atualizar, abrir o painel, iniciar com o Windows, sair.

Testado com o Start11 v3 beta, no Windows 11, a 125% de zoom, com a barra em baixo. A barra no topo ou vertical não usa o modo ilha.

Com a barra de tarefas à **esquerda ou à direita** (Windows 11 recente), as barras dão lugar a **dois círculos**, "Cursor" e "Other", com a percentagem dentro, acima da área de notificação. Esta disposição ainda não foi testada numa barra vertical real.

## Outros alinhamentos do Start11

O Start11 também deixa alinhar os ícones à esquerda ou só os botões ao centro. A ilha das barras procura sempre espaço livre entre as ilhas do Start11, por esta ordem:

- **Tudo ao centro:** canto esquerdo, como acima.
- **Botões ao centro:** ao lado da ilha do Iniciar, entre ela e a ilha dos botões.
- **Alinhado à esquerda:** entre a ilha dos ícones e a área de notificação, encostada a esta.

Se o primeiro espaço não chegar, usa o maior que couber. Se nenhum couber, as barras flutuam (ver abaixo). Os estilos Sólido e Arredondado do Start11 não têm ilhas separadas e mantêm o comportamento da 1.2.6.

## Quando a ilha das janelas ocupa o espaço

Com muitas janelas abertas, a ilha dos ícones do Start11 cresce para a esquerda e deixa de haver espaço para a ilha das barras. Em vez de ficarem por cima dos ícones, as barras **flutuam por cima da barra de tarefas**, no canto esquerdo, mantendo o aspeto de ilha:

- **Esbatidas.** Ficam a cerca de 40% de opacidade e só ficam totalmente visíveis quando o rato passa por cima, para tapar o menos possível.
- **Arrastáveis.** Aqui podem-se arrastar para qualquer ponto do ecrã, também para outro monitor. A posição fica em `%LOCALAPPDATA%\CursorMeter\floating.txt`. Se esse monitor desaparecer, voltam ao canto esquerdo.
- **Escondíveis.** No menu (botão direito nas barras ou no ícone da área de notificação), "Esconder as barras flutuantes". Só vale enquanto não houver espaço para a ilha ou, no Windows 11, a barra de tarefas estiver auto-ocultada.
- **Voltam sozinhas.** Quando fechas janelas e a ilha volta a caber, as barras regressam ao canto da barra de tarefas. Pedem uns pixéis a mais para voltar do que para sair, para não oscilarem.

## Quando a barra de tarefas se auto-oculta

**Só no Windows 11.** Aqui as barras são uma janela por cima da barra de tarefas, por isso podem ficar à vista quando ela se esconde. Foi testado com o **Start11 v2**, que esconde a barra sem a mover. A auto-ocultação do próprio Windows 11, sem Start11, está tratada no código mas ainda não foi experimentada.

No **Windows 10 sem Start11** as barras são filhas da barra de tarefas e desaparecem com ela, tal como a ilha. Nada disto se aplica: não há barras flutuantes nem transição suave na auto-ocultação.

Com a barra de tarefas do Windows 11 em auto-ocultação, as barras seguem a definição **Barras flutuantes**:

- **Ligada (por omissão):** as barras flutuam, esbatidas, encostadas ao canto esquerdo do ecrã, junto à borda onde a barra de tarefas se esconde. Arrastam-se como as outras barras flutuantes e partilham a mesma posição guardada.
- **Desligada:** as barras escondem-se com a barra de tarefas.

Quando a barra de tarefas volta a aparecer, as barras regressam ao seu sítio nela. Nos dois sentidos as barras deslizam durante cerca de 200 ms em vez de saltarem; a definição **Transição suave** (ligada por omissão) desliga isso. A aplicação reconhece a barra escondida pelo encolher para um fio (Windows), por a janela estar escondida, transparente ou fora do ecrã, ou por a sua região ficar vazia, que são as formas como o Start11 pode escondê-la. Cada mudança destes sinais fica no registo, em linhas `Placement: taskbar probe`.

Com a opção do Start11 "Only hide when a window is maximized or overlapping the taskbar", as barras encostadas à barra de tarefas podem contar como uma janela por cima dela, e o Start11 escondê-la. Ao flutuarem, deixam de a tapar e o Start11 mostra-a outra vez, e assim por diante, várias vezes por segundo. A aplicação reconhece essa sequência (cinco mudanças seguidas em pouco tempo) e deixa as barras flutuantes, sem voltarem a encostar, até as moveres, mudares as barras flutuantes nas definições ou passarem dez minutos. Fica no registo como `the taskbar hides and shows as the bars move`.

## Definições

Botão direito nas barras ou no ícone da área de notificação, **Definições…**. A janela é parecida com a do Start11: secções à esquerda, um cartão por definição e, em cima, uma pré-visualização das barras que acompanha cada alteração. As secções dependem da barra de tarefas escolhida em **Barra de tarefas**: só aparecem as que lhe servem. Tudo se aplica logo e fica em `%LOCALAPPDATA%\CursorMeter\settings.txt`.

- **Barra de tarefas:** escolhe Windows, Start11 ou Windhawk, as barras visíveis e se mostram a quota usada ou a disponível. Com o Start11, indica também se o estilo Ilhas está ativo.
- **Estilo ilha** (Start11 e Windhawk): recomendado quando há uma ilha compatível e espaço livre na horizontal. A preferência só altera o CursorMeter. Com o Start11 v3, o estilo segue as ilhas do Start11. Com o Windhawk, podes personalizar as medidas e o aspeto.
- **Indicadores circulares:** na vertical, cada grupo passa automaticamente a um anel com a percentagem ao centro. Podes definir a espessura e o diâmetro máximo.
- **Aspecto geral:** o tema, a opacidade, o contorno e os cantos da caixa; o tamanho e a cor do texto e a espessura das barras, que valem em todo o lado; e as margens internas, com um interruptor para manterem a esquerda e a direita iguais (simetria). Com o estilo ilha activado, o fundo e os cantos só se aplicam quando a aplicação passa ao modo flutuante, e a página avisa disso.
- **Cores:** texto secundário, as duas pools, aviso, crítico e contorno. A cor do texto está em **Aspecto geral**. Para o tema transparente, escolhe um texto claro ou escuro conforme a tua barra de tarefas.
- **Utilização e alertas:** de quanto em quanto tempo lê a quota (1, 3, 5 ou 10 minutos) e a partir de que valor a barra passa a aviso (70% por omissão) e a crítico (90%).
- **Barras flutuantes** (em todos os modos): ligar ou desligar. Com elas ligadas, opacidade em repouso, transição suave (deslizar em vez de saltar quando a barra de tarefas do Windows 11 se auto-oculta) e repor a posição. A opção **Personalizar texto, cor e espessura** dá às barras flutuantes um aspecto diferente do de **Aspecto geral**; só então aparece o grupo com esses três valores.
- **Geral:** iniciar com o Windows, esconder as barras em ecrã inteiro (ligado por omissão) e repor todas as definições. Com isto ligado, as barras desaparecem enquanto um jogo, um vídeo ou outra aplicação ocupa o ecrã todo e voltam quando ela sai. A app usa o mesmo estado do Windows que suspende as notificações nessa situação, por isso uma janela só maximizada não conta.

O tema, a opacidade, o contorno e os cantos valem só **fora do modo ilha**: nas barras integradas, nos indicadores circulares e quando as barras flutuam. O tema transparente não foi testado no Windows 10.

## Windhawk: a ilha da esquerda

Se personalizas a barra de tarefas com o [Windhawk](https://windhawk.net), as barras podem ser a ilha da esquerda de uma barra feita de três ilhas: as barras, as aplicações no centro e a área de notificação à direita. É a configuração **Windhawk**.

**Qual barra tens.** Na primeira vez que a app abre, pergunta se usas a barra do Windows, o Start11 ou o Windhawk, e sugere o que encontrou instalado. A resposta fica em `settings.txt` e muda-se em **Definições**, **Barra de tarefas**. Se fechares a pergunta sem responder, volta a aparecer no arranque seguinte. A opção Start11 mantém o comportamento descrito acima.

**O que lê do Windhawk.** Só lê, nunca escreve, as definições dos mods em `HKLM\SOFTWARE\Windhawk\Engine\Mods`:

- do mod **Adaptive Taskbar Island**, `leftReservePx` e `safetyGapPx`. A ilha começa na margem esquerda e nunca passa de `leftReservePx - safetyGapPx` píxeis físicos, por isso nunca se sobrepõe à ilha central, seja qual for a largura que ela tenha. Os valores são os que estão ativos no registo, não os predefinidos do mod;
- do **Windows 11 Taskbar Styler**, a cor e a opacidade do fundo (`DockBackground`), o raio dos cantos e as folgas de cima e de baixo (`DockTopGap`, `DockBottomGap`). Servem para os valores em **Automático**. Sem o styler, usa `#202020` a 85%, raio 10 e folga 3.

**Contorno da ilha.** Nas constantes de estilo do Windows 11 Taskbar Styler, `IslandOutlineEnabled=1` ativa o contorno e `IslandOutlineEnabled=0` desativa-o. A ilha e a pré-visualização seguem a espessura `IslandOutlineWidth` em DIP e a cor sólida ou o gradiente linear de `IslandOutlineBrush`. Sem estas constantes, a ilha fica sem contorno.

**Sem o Windhawk.** Se o mod Adaptive Taskbar Island não estiver instalado ou estiver desligado, as barras ficam junto à área de notificação, como numa barra de tarefas do Windows. Se o espaço reservado for demasiado estreito para as barras (menos de 96 px), acontece o mesmo.

**Definições da ilha.** Em **Estilo ilha**, podes ajustar a largura, altura, margens esquerda e inferior, raio dos cantos, cor e opacidade do fundo. As medidas usam píxeis independentes do ecrã (DIP). A opção **Automático** segue o Windhawk na altura, margem inferior, raio e opacidade. Para seguir a cor do fundo do Windhawk, usa **Repor** no respetivo campo. O texto, a espessura das barras e as margens internas da ilha são os de **Aspecto geral**. A ilha não se arrasta.

**Quando recalcula a posição.** Por eventos: mudanças da barra de tarefas (tamanho, escala, auto-ocultação), reinício do Explorer (`TaskbarCreated`), mudança de resolução ou de escala, e o computador a acordar. Uma verificação leve a cada 2 segundos fica como último recurso e só mexe nas janelas se o retângulo calculado mudou. Em ecrã inteiro as barras escondem-se, como no resto. As barras só aparecem na barra de tarefas principal, e só numa barra em baixo ou em cima.

**Animação.** Quando a utilização muda, as barras de progresso deslizam até ao novo valor em cerca de meio segundo. A janela não muda de tamanho nem de sítio.

## Sem o Start11 v3, ou sem ilhas

A aplicação continua a funcionar, com o comportamento anterior. Se as ilhas estiverem desligadas (estilo Sólido ou Arredondado), se o Start11 não estiver instalado, ou se não houver espaço, as barras aparecem numa caixa ao lado da área de notificação, junto ao relógio.

- **Windows 10:** as barras ficam dentro da barra de tarefas. Ao arrastar, param antes do botão Iniciar, da caixa de pesquisa e da Vista de Tarefas, para não desaparecerem por baixo deles.
- **Windows 11:** o sistema não mostra uma janela metida na barra: à escala de 100% não aparece nada, e à de 125% só aparece porque o Windows a amplia. As barras são desenhadas por cima da barra, no mesmo sítio, e seguem a escala do monitor.
- **Menu Iniciar e Vista de Tarefas:** com o menu Iniciar do Windows aberto, ou com a Vista de Tarefas, o Windows põe a barra por cima de qualquer janela normal. As barras ficam no mesmo sítio: a área que ocupam deixa de fazer parte da barra enquanto o menu está aberto, e volta ao normal quando fecha. Um clique num ícone da barra também não as esconde.
- **Posição:** arrasta para reposicionar. Fica em `%LOCALAPPDATA%\CursorMeter\offset.txt`.

## Instalador

Os instaladores instalam por utilizador e não pedem administrador por omissão. Na Mainland, o passo **Selecione o modo de instalação** deixa escolher o modo administrador experimental; se o escolheres, o botão Instalar pede elevação. O programa fica em `%LOCALAPPDATA%\Programs\CursorMeter`. A posição das barras, quando não estás no modo ilha, continua em `%LOCALAPPDATA%\CursorMeter\offset.txt`, por isso uma reinstalação não a apaga. O mesmo interruptor de arranque com o Windows está no menu do botão direito.
