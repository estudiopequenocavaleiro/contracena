# Release do Contracena

## Modelo recomendado

- Codigo fonte: GitHub repository privado no inicio.
- Instalador e atualizacoes: GitHub Releases.
- Empacotamento e auto-update: Velopack.

## Primeira configuracao

1. Crie um repositorio privado no GitHub.
2. Confirme se `Services/UpdateService.cs` aponta para o repositorio correto:

   ```csharp
   private const string GitHubRepositoryUrl = "https://github.com/estudiopequenocavaleiro/contracena";
   ```

3. Instale o CLI do Velopack:

   ```powershell
   dotnet tool install -g vpk
   ```

4. Gere a release:

   ```powershell
   .\scripts\build-release.ps1 -Version 0.1.0
   ```

5. Publique todos os arquivos da pasta `Releases` em uma GitHub Release.

## Atualizacoes futuras

1. Aumente a versao, por exemplo `0.1.1`.
2. Rode:

   ```powershell
   .\scripts\build-release.ps1 -Version 0.1.1
   ```

3. Publique os novos arquivos da pasta `Releases` em uma nova GitHub Release.

O app instalado pelo Velopack consulta as GitHub Releases e baixa a atualizacao quando houver uma versao mais nova.
