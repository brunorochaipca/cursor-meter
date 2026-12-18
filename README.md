<p align="center">
  <img src="assets/logo.png" alt="Logótipo do CursorMeter" width="128">
</p>

<h1 align="center">CursorMeter</h1>

<p align="center">
  O consumo do Cursor sempre à vista, na barra de tarefas.<br>
  Sem abrir o painel Usage.
</p>

<p align="center">
  <a href="https://github.com/brunorochaipca/cursor-meter/releases/latest"><b>Transferir a última versão</b></a>
  · Windows 10 e 11 · Zorin OS · <a href="LICENSE">MIT</a>
</p>

![A ilha do CursorMeter ao lado das ilhas do Start11 v3, no Windows 11](assets/taskbar.png)

## O que mostra

Duas barras discretas, uma por pool de quota do ciclo atual:

| Barra | O que é |
|---|---|
| **Cursor Models** | a quota dos modelos do Cursor (`autoPercentUsed`) |
| **Other Models** | a quota dos restantes modelos (`apiPercentUsed`) |

São as mesmas duas percentagens do painel Usage.

- **Clique** nas barras: abre o resumo.
- **Botão direito**: atualizar, abrir o painel ou mudar as definições.

## Instalar

### Windows

1. Transfere o instalador (`.exe`) da [última release](https://github.com/brunorochaipca/cursor-meter/releases/latest).
2. Corre-o. O Windows pode avisar que o publicador é desconhecido, porque o instalador não está assinado. Escolhe **Mais informações** e depois **Executar mesmo assim**.
3. Garante que tens a sessão iniciada no Cursor. As barras aparecem sozinhas na barra de tarefas.

Se o CursorMeter já estiver instalado, o instalador oferece **Atualizar** ou **Desinstalar primeiro**.

### Zorin OS

Pacote de 64 bits, sem sudo e sem precisar do .NET. Ver [Zorin OS](docs/zorin.md).

## Primeira utilização

Na primeira vez, o CursorMeter pergunta como está a tua barra de tarefas: **Windows**, **Start11** ou **Windhawk**.

- **Barra horizontal com espaço** para uma ilha do Start11 v3 ou do Windhawk: recomenda o **Estilo ilha**.
- **Barra vertical**: usa automaticamente **Indicadores circulares**.

Podes mudar tudo mais tarde nas **Definições** (botão direito nas barras). Ver [Windows e Start11](docs/windows.md).

## Compatibilidade

| Cenário | Como fica |
|---|---|
| **Windows 11** | Transparência real por cima da barra de tarefas. |
| **Windows 10** | O fundo das barras é opaco e copia a cor da barra de tarefas, porque o Windows 10 não permite transparência real neste caso. É uma aproximação. |
| **Start11 v3** | Funciona sem passos extra, incluindo as ilhas do Start11. |
| **Start11 v1 ou v2** | Precisa do modo administrador experimental, explicado abaixo. |
| **Windhawk** | Ilha da esquerda. Ver [Windhawk: a ilha da esquerda](docs/windows.md#windhawk-a-ilha-da-esquerda). |
| **Zorin OS** | Extensão do GNOME Shell. Ver [Zorin OS](docs/zorin.md). |

### Start11 anterior ao v3

Com o **Start11 v1 ou v2**, depois de abrires e fechares o menu Iniciar ou a Vista de Tarefas **com o rato**, a barra de tarefas fica por cima das barras até ao próximo clique. O modo administrador experimental (UIAccess) resolve isto. Com o Start11 v3, ou sem Start11, não é preciso.

- O instalador deteta o Start11 anterior ao v3 e recomenda este modo no passo **Selecione o modo de instalação**.
- A permissão pede-se uma vez, ao instalar, e fica guardada numa Tarefa Agendada.
- Se o UIAccess não ficar ativo, a app continua a funcionar sem ele.

Detalhe em [modo administrador experimental](docs/mainland.md).

## Privacidade

O CursorMeter lê a sessão que o próprio Cursor guardou quando iniciaste sessão, em `%APPDATA%\Cursor\User\globalStorage\state.vscdb`. Se essa sessão expirar, usa a sessão de cursor.com que estiver no Firefox.

Não envia nada para além do pedido de uso ao próprio Cursor.

## Algo não aparece?

Botão direito nas barras, **Acerca de**, **Enviar registos**: copia o registo e abre uma issue no GitHub. Mais ajuda em [resolução de problemas](docs/resolucao-de-problemas.md).

## Saber mais

- [Windows e Start11](docs/windows.md): ilhas, barras flutuantes, definições e modo sem ilhas.
- [Zorin OS](docs/zorin.md): a extensão do GNOME Shell, cliques e onde procura a sessão.
- [Resolução de problemas](docs/resolucao-de-problemas.md)
- [Compilar a partir do código](docs/compilar.md)

O Start11 é um produto da Stardock, pago e independente deste projeto. O CursorMeter não o inclui nem tem qualquer ligação à Stardock.

## Licença

[MIT](LICENSE). O Avalonia, a interface, tem a sua própria licença MIT.
