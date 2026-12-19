# Contracena

**Um controle preciso para guiar o olhar da sua apresentação.**

O Contracena é um aplicativo para **aulas, demonstrações de software e apresentações no Windows**. Ele permite escolher o que o público vê enquanto você continua trabalhando no seu próprio ambiente: consultando referências, preparando arquivos ou mantendo anotações abertas.

O projeto nasceu de uma necessidade em aulas e treinamentos de arte 3D, games, cinema e impressão 3D. Além de separar a área de trabalho da apresentação, o Contracena oferece ferramentas para destacar o ponto de uma explicação sem precisar configurar um software de broadcasting completo.

## Como funciona

Você organiza programas, monitores ou imagens em **cenas**. O painel do Contracena mostra o preview e os controles; ao iniciar a apresentação, ele abre uma **janela separada** com a imagem destinada ao público. Essa janela pode ser movida para outra tela, colocada em tela cheia ou selecionada para compartilhamento em um aplicativo de aula online.

As ferramentas acionadas no painel aparecem na janela apresentada. Para uma aula online, compartilhe essa janela pelo aplicativo que você já utiliza.

## Recursos

- **Cenas e fontes:** crie e reordene cenas, ajuste nome, ícone e cor de identificação, e adicione janelas de programas, um monitor específico ou imagens. Posicione e redimensione as fontes no preview.
- **Troca de cenas:** escolha entre troca imediata, corte, fade, zoom e slide, com controle de velocidade. As animações aparecem na apresentação.
- **Controle da apresentação:** inicie e encerre a janela apresentada; mova, redimensione ou coloque-a em tela cheia no monitor desejado. Use **Congelar** para manter um quadro ou **Ocultar** para mostrar uma tela preta sem encerrar a sessão.
- **Guia visual:** use Spotlight e zoom para focalizar uma área, destaque o cursor real ou desenhe no preview com caneta, seta, círculo e retângulo. Ajuste cor, espessura e duração da tinta: 3, 5 ou 10 segundos, ou permanente.
- **Modo apresentação do painel:** amplie o preview e mantenha os controles essenciais em uma barra compacta. O modo meia tela pode ficar à direita ou à esquerda.
- **Personalização:** configure atalhos, tema claro ou escuro, tamanho da interface e formato e tamanho do cursor. A qualidade de captura pode ser ajustada conforme o desempenho do computador.

Na **0.1.18 Beta**, a fonte Monitor permite escolher cada tela separadamente. Ao capturar uma janela do Photoshop, menus auxiliares nativos, como o painel de pincéis, também entram no preview e na apresentação. [Veja as notas completas da versão](docs/0.1.18-beta.md).

## Primeiros passos

1. Crie uma cena ou use a **Cena 1** criada ao abrir o aplicativo.
2. Clique em **Adicionar fonte** e escolha um programa, um monitor ou uma imagem.
3. Ajuste a posição e o tamanho da fonte no preview. Se precisar, crie outras cenas e configure as transições.
4. Clique em **Iniciar transmissão** e leve a janela de apresentação até a tela ou o aplicativo de aula desejado.
5. Troque cenas e use as ferramentas durante a explicação. Ao terminar, clique em **Encerrar transmissão**.

Alguns atalhos padrão: **F1** alterna a tela cheia da apresentação; **F2** abre o modo apresentação do painel; **F3** alterna a meia tela; **F4** troca o lado da meia tela. **Ctrl+1** a **Ctrl+0** selecionam cenas pela posição. Todos podem ser alterados em **Configurações → Atalhos**.

## Instalação e atualizações

Baixe **Contracena-win-Setup.exe** na página de [Releases](https://github.com/estudiopequenocavaleiro/contracena/releases). O instalador inclui os componentes necessários para executar o aplicativo. Há também um pacote portátil para uso sem instalação.

O aplicativo **instalado** verifica atualizações ao abrir. Se encontrar uma versão nova, ele pede sua confirmação antes de baixar e reiniciar. Você também pode verificar em **Configurações → Versão e atualizações**. Cenas e preferências ficam no perfil do usuário e são preservadas durante a atualização. A execução direta de um arquivo da pasta `publish` não ativa esse mecanismo.

A **0.1.14 LTS** permanece como versão estável; a **0.1.18 Beta** reúne os ajustes mais recentes e está marcada como pré-lançamento. O índice de atualização atual aponta para a beta. Consulte as notas da release antes de atualizar uma instalação usada em aula.

## Desenvolver

O projeto é feito em **.NET 8 e WPF**. Para executar o código, use Windows com o .NET 8 SDK:

```powershell
dotnet run --project PresentationApp.csproj
dotnet run --project Tests/RenderingChecks/RenderingChecks.csproj -c Release
```

Os testes de captura nativa também podem ser executados com `--native`, `--auxiliary` e `--monitors`; veja [Tests/RenderingChecks/README.md](Tests/RenderingChecks/README.md). Para gerar o instalador e os pacotes de atualização, consulte o [guia de publicação](docs/release.md).
