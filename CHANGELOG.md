# Changelog

## 1.5.0 — 18 de Dezembro de 2026

Versão final da 1.5.0 para Windows x64. Reúne as alterações desde a [RC2](https://github.com/brunorochaipca/cursor-meter/releases/tag/v1.5.0-rc.2).

### Start11

- **Esquema Realce:** as barras copiam o tom escuro da cor de destaque do Windows, o mesmo que a barra do Windows usa, e já não ficam pretas.
- **Barra simples do Start11:** o texto fica legível nos esquemas escuros (por exemplo Brasa) e claros (Claro, Geada), com o texto branco ou quase preto. Os valores quentes mantêm a cor própria.
- **Cor de janela maximizada:** com ilhas, quando o Start11 muda a cor da barra por haver uma janela maximizada, a ilha do CursorMeter segue-a e o texto adapta-se. Sem o interruptor ligado no Start11, nada muda.
- **Tema Transparente:** numa barra de tarefas clara, o texto passa a ser escuro.
- **Tema Escuro:** ao escolhê-lo, repõe a opacidade e as cores do texto. **Seguir o Start11** copia a cor do texto da barra e acompanha as mudanças do Start11 sem reiniciar.
- **Barra do Windows com ajustes do Start11:** a opção `TaskbarIslands` é ignorada quando a barra do Start11 não está em uso, para não procurar ilhas que não existem.

### Testes automatizados

- Os testes do consumo extra usam uma hora fixa e já não falham nas primeiras horas do dia.

### Validação

- Compilação Release sem erros nem avisos. Passaram os 255 testes automatizados.
- Testado numa VM com Start11 v3: esquemas Claro, Escuro, Realce, Geada e Brasa, modo só Windows, Windows com ajustes, barra do Start11 com ilhas, e janela maximizada com cor própria (interruptor ligado e desligado).
- Não testados: a cor com janela maximizada com o desfoque do papel de parede, a transparência própria desse estado (a ilha usa a da ilha normal), o tema Transparente numa barra escura, as barras flutuantes com "Seguir o Start11" e o instalador num Windows sem Start11.
- Ao arrastar as barras na barra do Start11 sem ilhas, podem cobrir os ícones de Iniciar e Pesquisa. É uma limitação conhecida, por resolver.

[Comparar a RC2 com a 1.5.0](https://github.com/brunorochaipca/cursor-meter/compare/v1.5.0-rc.2...v1.5.0)
## 1.5.0-rc.2 — 17 de Dezembro de 2026

Segunda versão candidata à 1.5.0 da edição Mainland para Windows x64. Reúne as alterações desde a [RC1](https://github.com/brunorochaipca/cursor-meter/releases/tag/v1.5.0-rc.1).

### Ilhas do Start11 v3

- A ilha acompanha a forma e a inclinação das restantes ilhas: cantos chanfrados, folha, bilhete, trapézio e paralelogramo. A opção **Copiar cantos da ilha** só aparece com o Start11.
- O contorno segue a espessura e a cor do Start11. Com o efeito de vidro e uma cor escolhida, o gradiente começa mais claro no topo e termina na cor escolhida.
- Com desfoque, o fundo é sólido. Sem desfoque, respeita a transparência. Sobre fundos claros, o texto e as barras escurecem para facilitar a leitura. O texto acompanha o tipo de letra da barra do Windows 11.

### Contorno do Windhawk

- A ilha e a pré-visualização seguem as constantes do **Windows 11 Taskbar Styler**. `IslandOutlineEnabled=1` activa o contorno, `IslandOutlineWidth` define a espessura em DIP e `IslandOutlineBrush` indica a cor sólida ou o gradiente linear, incluindo a direcção e a posição de cada cor.
- Com `IslandOutlineEnabled=0` ou valores em falta ou inválidos, a ilha mantém o fundo sem contorno. O CursorMeter não altera o Windhawk.

### Definições e personalização

- **Aspecto geral** reúne o tamanho do texto (9 a 14 px, com 11 px por omissão), a cor do texto, a espessura das barras e as margens internas. As margens esquerda e direita (0 a 32 px) começam sincronizadas e podem ser ajustadas em separado. As definições anteriores da ilha do Windhawk são migradas automaticamente.
- **Estilo ilha** reúne as opções exclusivas das ilhas e dá acesso às margens. Um aviso em **Aspecto geral** explica quando o fundo e os cantos só se aplicam às barras flutuantes.
- **Barras flutuantes** podem ter texto, cor e espessura próprios. Ao activar a personalização, os valores iniciais são os de **Aspecto geral**.
- A aplicação e o instalador passam a usar a grafia anterior ao Acordo Ortográfico de 1990. Para testar as ilhas com quotas simuladas, está disponível o ficheiro `%LOCALAPPDATA%\CursorMeter\demo.txt`.

### Validação

- Compilação Release sem erros nem avisos. Passaram os 255 testes automatizados, incluindo o gradiente do Windhawk e os casos de contorno desligado ou inválido.
- No PC com Windhawk a 125%, comparámos a ilha antes e depois: o contorno de 2 DIP reproduziu o gradiente vertical de três cores sem alterar a posição nem as dimensões da ilha.
- Numa VM com Start11 v3, durante o desenvolvimento, foram verificadas as formas bilhete, folha, chanfrado e paralelogramo, os contornos sólido e por omissão e a página **Aspecto geral**.
- Não foram testados o instalador da RC2, as últimas alterações às definições na VM, a pré-visualização do contorno do Windhawk, todas as combinações de cores e transparência do Start11 nem o comportamento com janelas maximizadas.

[Comparar a RC1 com a RC2](https://github.com/brunorochaipca/cursor-meter/compare/v1.5.0-rc.1...v1.5.0-rc.2)

## 1.5.0-rc.1

**Leituras do Start11 e do Windhawk nas definições de "Estilo ilha".**

- **Start11:** a aplicação lê do Start11 o estado do estilo Ilhas, a cor, a opacidade, o contorno e a espessura do contorno. Cada valor distingue "lido" de "em falta", e o que falta aparece como aviso com o valor predefinido que passa a usar.
- **Windhawk, origem dos valores:** a reserva à esquerda e a distância de segurança indicam se vêm do Windhawk ou são os valores predefinidos. O mesmo vale para a altura, a margem inferior, o raio, a cor e a opacidade do fundo.
- **Windhawk, opacidade:** passa a ler a opacidade de uma constante (`$nome`) e não só de um valor literal.
- **Windhawk, largura da ilha:** ajusta-se à reserva do Windhawk. O cartão mostra o espaço disponível em pixéis físicos e em DIP, e avisa quanto é preciso aumentar a `leftReservePx` quando a largura guardada não cabe.
- **Windhawk, margem e pré-visualização:** a margem esquerda entra na conta da largura disponível. A pré-visualização usa a largura limitada e esconde-se se não houver espaço mínimo.
- **Avisos:** as linhas de aviso passam a ser mostradas na cor de aviso.

## Histórico de desenvolvimento entre a RC1 e a RC2

Os números `rc.2` a `rc.20` abaixo identificam compilações internas, não versões publicadas. A RC2 pública inclui todas estas etapas e acrescenta o contorno do Windhawk.

<details>
<summary>Ver as 19 etapas internas e os testes da época</summary>

### 1.5.0-rc.2

- Os valores por omissão da ilha do Start11 3 são lidos do próprio Start11, incluindo a espessura de 5 px.
- Primeiro contorno vítreo, como o do Start11 3.

### 1.5.0-rc.3

- Cores escuras no texto e nas barras quando a ilha é clara.
- Contorno vítreo mais próximo do Start11.

### 1.5.0-rc.4

- O contorno vítreo mantém a cor até ao fundo, como no Start11.

### 1.5.0-rc.5

- A ilha é sólida com o desfoque ligado. A transparência só vale sem desfoque.

### 1.5.0-rc.6

- O texto das ilhas do Start11 tem o aspecto do texto do Start11.
- **`demo.txt`:** dados simulados em `%LOCALAPPDATA%\CursorMeter\demo.txt`, para testar as ilhas sem consumo real.

### 1.5.0-rc.7

- Sem a cor de aviso no texto das ilhas do Start11.
- Corrigida a corrida ao ler o `demo.txt`.

### 1.5.0-rc.8

- O texto usa suavização em cinzento e o tipo de letra da barra do Windows 11.

### 1.5.0-rc.9

- **Formas e inclinações das ilhas do Start11:** chanfrado, folha, bilhete, trapézio e paralelogramo.

### 1.5.0-rc.10

- O contorno de cor escolhida, nos esquemas do Start11, desenha-se na cor lida.

### 1.5.0-rc.11

- O contorno de cor escolhida ganha o brilho vítreo (clareado) do Start11 3.

### 1.5.0-rc.12

- O contorno vítreo de cor escolhida passa a gradiente vertical: clareado em cima e cor pura em baixo.

### 1.5.0-rc.13

- "Copiar cantos da ilha" só existe com o Start11. Sem Start11, só há o raio dos cantos.

### 1.5.0-rc.14

- **Margens internas:** as margens esquerda e direita, dentro da caixa, passam a ser personalizáveis (0 a 32 px), no Start11 e no Windhawk.
- A margem interna antiga da ilha do Windhawk migra para as duas novas.

### 1.5.0-rc.15

- As margens internas ficam **sincronizadas** por omissão, para o texto ter simetria. O interruptor "Sincronizar esquerda e direita" deixa defini-las em separado.

### 1.5.0-rc.16

- As margens internas passam a ser um grupo próprio nas definições.

### 1.5.0-rc.17

- Tudo o que é só das ilhas fica na página "Estilo ilha".
- As margens internas ficam em "Aspecto geral", com um atalho em "Estilo ilha".

### 1.5.0-rc.18

- **Aspecto geral:** o tamanho do texto (agora 80 a 140 %), a cor do texto e a espessura das barras passam a ser gerais. O texto, a cor e a espessura da ilha do Windhawk migram para os gerais.
- **Barras flutuantes:** o interruptor "Personalizar texto, cor e espessura" dá-lhes um aspecto próprio. O grupo com os três valores só aparece com o interruptor ligado e arranca igual ao geral.
- **Fundo e cantos:** nota a dizer que, com o estilo ilha activo, só se aplicam no modo flutuante.
- **Cores:** a página perde os cartões do texto.
- **Ortografia pré-AO90** no programa, no instalador e nas páginas de documentação tocadas ("Aspecto geral", "activo", "Actualizar", "detectar", "excepções"). O resto da documentação e o `AGENTS.md` mantêm-se em AO90.

### 1.5.0-rc.19

- O tamanho do texto mostra-se em **px** (9 a 14 px, com 11 px como tamanho normal). Guarda-se em percentagem, como o painel do Linux.

### 1.5.0-rc.20

- O aviso do estilo ilha é uma caixa de informação ao estilo do InfoBar do WinUI 3, com faixa lateral, ícone, título e texto.
- Só aparece com o estilo ilha activo e acompanha as definições com a janela aberta.

### Testado e não testado

Na rc.20, os 249 testes passam.

- **Testado na VM com o Start11 3 (até à rc.13):** formas e inclinações (bilhete, folha, chanfrado, paralelogramo), contorno sólido e por omissão, e a página "Aspecto geral".
- **Por testar:**
  - as definições da rc.14 à rc.20 na VM (margens, grupos, aviso, tamanho em px, barras flutuantes);
  - as páginas do Windhawk, que a VM não permite;
  - cores claras personalizadas com o gradiente, contorno desligado, cor de preenchimento personalizada e a opção da janela maximizada.

</details>
