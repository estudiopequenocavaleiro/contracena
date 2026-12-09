# Publicar o Contracena

O código e as releases ficam em `estudiopequenocavaleiro/contracena`. O empacotamento usa Velopack. A 0.1.14 LTS é a release estável; a 0.1.16 Beta e futuras versões de teste devem ser marcadas como **pre-release** no GitHub. O app do canal de testes consulta o índice público ao abrir, mas só baixa e reinicia após o usuário escolher **Atualizar**.

## Preparar

1. Incrementar a versão. A próxima versão deve ser maior que a última prévia instalada.
2. Executar `dotnet run --project Tests/RenderingChecks/RenderingChecks.csproj -c Release`.
3. Gerar o executável self-contained e o pacote com `vpk pack`. O script `scripts/build-release.ps1` faz ambos quando `vpk` está instalado.
4. Conferir nome, autor, ícone e `releases.win.json` no diretório de saída.

## Publicar pré-lançamento

1. Enviar o código revisado para `main` e criar a tag correspondente à versão do pacote.
2. Criar a release marcada como pré-lançamento.
3. Anexar ao **mesmo release** o instalador, o `.nupkg`, `releases.win.json` e os demais ativos gerados pelo Velopack.
4. Depois que a release estiver pública, atualizar `docs/updates/releases.win.json` na branch `main` com a versão, hashes e tamanho do pacote. `FileName` deve ser a URL absoluta do `.nupkg` na release. Publicar esse índice por último evita apontar para um pacote ausente.
5. Conferir o índice público via `SimpleWebSource` com uma instalação anterior. Não marcar a prévia como release estável.

O `SimpleWebSource` lê o índice em `raw.githubusercontent.com`; a URL absoluta do pacote aponta para GitHub Releases. Assim a consulta não depende da API anônima do GitHub nem de token embutido. Downloads e reinícios dependem de consentimento; falhas na consulta não impedem a apresentação. A atualização de uma instalação real deve ser testada antes de promover qualquer prévia a estável.
