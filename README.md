# Contracena

O Contracena é um painel para apresentações e aulas no Windows. Ele organiza cenas com fontes de tela, permite trocar de cena durante a transmissão e inclui anotações, spotlight, congelamento, ocultação e destaque do cursor.

## Instalar

Baixe `Contracena-win-Setup.exe` em [Releases](https://github.com/estudiopequenocavaleiro/contracena/releases). O instalador inclui os componentes necessários do aplicativo. A versão portátil também está disponível nas releases.

## Atualizações

A versão de testes verifica um índice público de atualizações ao abrir. Ela **avisa antes de baixar** e oferece **Atualizar** ou **Depois**. Também é possível verificar pela aba **Configurações → Versão e atualizações**. As preferências e cenas ficam no perfil do usuário e são preservadas na atualização. O executável aberto diretamente da pasta `publish` não se atualiza pelo Velopack; use a versão instalada ou portátil empacotada.

A 0.1.14 LTS é a versão estável; a 0.1.16 Beta está no canal de testes. Versões beta são publicadas como pré-lançamentos no GitHub.

## Desenvolver

Requer .NET 8 SDK no Windows.

```powershell
dotnet run --project PresentationApp.csproj
dotnet run --project Tests/RenderingChecks/RenderingChecks.csproj -c Release
```

Para gerar um instalador, instale a ferramenta `vpk` do Velopack e consulte [docs/release.md](docs/release.md).
