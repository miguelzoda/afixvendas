param(
    [switch]$SkipFrontendBuild,
    [string]$DotnetPath = ""
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

if ([string]::IsNullOrWhiteSpace($DotnetPath)) {
    $portableDotnet = "C:\Users\MiguelOda-AfixCode\Downloads\vendas afix\AfixPrice\.runtime-local\dotnet-10.0.404\dotnet.exe"
    if (Test-Path $portableDotnet) {
        $DotnetPath = $portableDotnet
    } else {
        $DotnetPath = "dotnet"
    }
}

$shortSha = (& git rev-parse --short HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($shortSha)) {
    throw "Falha ao obter commit SHA via git."
}
$dataStamp = (Get-Date).ToString("yyyyMMdd")

$apiDir = Join-Path $repoRoot "backend\src\CalculoDespesas.Api"
$wwwrootDir = Join-Path $apiDir "wwwroot"
$frontendDir = Join-Path $repoRoot "frontend"

if (-not $SkipFrontendBuild) {
    Write-Host "1/5 Compilando frontend Angular..."
    Push-Location $frontendDir
    try {
        & npm.cmd run build
        if ($LASTEXITCODE -ne 0) { throw "Falha no build do frontend Angular." }
    } finally {
        Pop-Location
    }

    if (-not (Test-Path $wwwrootDir)) {
        New-Item -ItemType Directory -Path $wwwrootDir | Out-Null
    }
    Get-ChildItem -Path $wwwrootDir -Force | Where-Object { $_.Name -ne ".gitkeep" } | Remove-Item -Recurse -Force
    $distBrowser = Join-Path $frontendDir "dist\frontend\browser"
    Copy-Item -Path (Join-Path $distBrowser "*") -Destination $wwwrootDir -Recurse -Force
} else {
    Write-Host "1/5 Pulando build do frontend (-SkipFrontendBuild) e validando wwwroot existente..."
    if (-not (Test-Path (Join-Path $wwwrootDir "index.html"))) {
        throw "wwwroot/index.html nao encontrado. Execute sem -SkipFrontendBuild."
    }
}

$publicadoDir = Join-Path $repoRoot "publicado"
$stageDir = Join-Path $publicadoDir "AfixVendas-IIS-Deploy"
$appDir = Join-Path $stageDir "app"
$sqlDir = Join-Path $stageDir "sql"
$configDir = Join-Path $stageDir "config"
$zipPath = Join-Path $publicadoDir "AfixVendas-IIS-Deploy-$dataStamp-$shortSha.zip"

Write-Host "2/5 Preparando pasta de staging em $stageDir..."
if (Test-Path $stageDir) { Remove-Item -Path $stageDir -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item -Path $zipPath -Force }
New-Item -ItemType Directory -Path $appDir, $sqlDir, $configDir -Force | Out-Null

Write-Host "3/5 Executando dotnet publish -c Release..."
& $DotnetPath publish (Join-Path $apiDir "CalculoDespesas.Api.csproj") -c Release -o $appDir
if ($LASTEXITCODE -ne 0) { throw "Falha no dotnet publish -c Release." }

# Auditoria de seguranca e integridade no app/
$obrigatorios = @(
    "CalculoDespesas.Api.dll",
    "web.config",
    "appsettings.json",
    "wwwroot\index.html"
)
foreach ($item in $obrigatorios) {
    if (-not (Test-Path (Join-Path $appDir $item))) {
        throw "Arquivo obrigatorio ausente no publish: $item"
    }
}
$mainJs = Get-ChildItem (Join-Path $appDir "wwwroot") -Filter "main-*.js"
$stylesCss = Get-ChildItem (Join-Path $appDir "wwwroot") -Filter "styles-*.css"
if ($mainJs.Count -eq 0 -or $stylesCss.Count -eq 0) {
    throw "Bundle Angular ausente no wwwroot publicado (main-*.js ou styles-*.css)."
}

if (Test-Path (Join-Path $appDir "appsettings.Development.json")) {
    throw "Auditoria falhou: appsettings.Development.json vazou para o publish!"
}
if (Test-Path (Join-Path $appDir "appsettings.Production.json")) {
    throw "Auditoria falhou: appsettings.Production.json vazou para o publish!"
}
if (Test-Path (Join-Path $appDir "data")) {
    throw "Auditoria falhou: pasta data/ vazou para o publish!"
}
if (Test-Path (Join-Path $appDir ".env")) {
    throw "Auditoria falhou: .env vazou para o publish!"
}
$dbFiles = Get-ChildItem -Path $appDir -Recurse -Filter "*.db*" -ErrorAction SilentlyContinue
if ($dbFiles.Count -gt 0) {
    throw "Auditoria falhou: arquivos *.db* vazaram para o publish!"
}

Write-Host "4/5 Copiando scripts SQL, template de producao, LEIA-ME-TI.md e MANIFEST.txt..."
$sqlInitialSrc = Join-Path $repoRoot "docs\sql\001_initial_sqlserver.sql"
$sqlUpgradeSrc = Join-Path $repoRoot "docs\sql\002_logistica_operacoes_sqlserver.sql"
Copy-Item -Path $sqlInitialSrc -Destination $sqlDir -Force
Copy-Item -Path $sqlUpgradeSrc -Destination $sqlDir -Force

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

$exemploProd = @'
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Database": {
    "Provider": "SqlServer"
  },
  "ConnectionStrings": {
    "Default": "Server=SEU_SERVIDOR_SQL;Database=AFIX_VENDAS;User Id=USUARIO_AFIXVENDAS;Password=TROCAR_SENHA_SQL;TrustServerCertificate=True;"
  },
  "Auth": {
    "JwtSecret": "TROCAR_POR_CHAVE_ALEATORIA_SEGURA_COM_PELO_MENOS_32_CARACTERES",
    "TokenExpirationHours": 12,
    "InitialAdminEmail": "admin@afixcode.com.br",
    "InitialAdminPassword": "TROCAR_POR_SENHA_FORTE_INICIAL"
  },
  "Cors": {
    "AllowedOrigins": [
      "https://vendas.afixcode.com.br"
    ]
  },
  "Mcp": {
    "PublicBaseUrl": "https://vendas.afixcode.com.br"
  }
}
'@
[System.IO.File]::WriteAllText((Join-Path $configDir "appsettings.Production.EXAMPLE.json"), $exemploProd, $utf8NoBom)

$deployDoc = [System.IO.File]::ReadAllText((Join-Path $repoRoot "docs\DEPLOY_IIS.md"), [System.Text.Encoding]::UTF8)
$leiaMeHeader = @"
# Pacote de Publicacao — AfixVendas ($dataStamp · commit $shortSha)

## Estrutura deste Pacote
- ``app/`` — Aplicacao compilada em Release (.NET 10 + Angular SPA em ``wwwroot/`` + ``web.config``).
- ``sql/`` — Scripts DDL para SQL Server (``001_initial_sqlserver.sql`` para banco novo e ``002_logistica_operacoes_sqlserver.sql`` para upgrade).
- ``config/`` — Modelo ``appsettings.Production.EXAMPLE.json`` com as chaves de producao.
- ``MANIFEST.txt`` — Inventario do build, commit Git e hashes SHA-256.

## Passo a Passo Rapido para a TI
1. Criar o banco ``AFIX_VENDAS`` no SQL Server e executar ``sql/001_initial_sqlserver.sql``.
2. Copiar todo o conteudo de ``app/`` para ``C:\inetpub\wwwroot\afixvendas``.
3. Copiar ``config/appsettings.Production.EXAMPLE.json`` para ``C:\inetpub\wwwroot\afixvendas\appsettings.Production.json`` e preencher a connection string, ``Auth.JwtSecret`` (>= 32 chars), ``Auth.InitialAdminPassword`` e URL HTTPS publica.
4. Criar um **Site IIS dedicado na raiz ``/``** (nao usar subdiretorio virtual) apontando para ``C:\inetpub\wwwroot\afixvendas``, com App Pool em **No Managed Code** e binding **HTTPS** valido.
5. Testar ``GET https://SEU_DOMINIO/health`` (deve retornar ``200 OK``) e ``GET https://SEU_DOMINIO/swagger`` (deve retornar ``404``).

---

"@
[System.IO.File]::WriteAllText((Join-Path $stageDir "LEIA-ME-TI.md"), ($leiaMeHeader + $deployDoc), $utf8NoBom)

$appFiles = Get-ChildItem -Path $appDir -Recurse -File
$utcNow = (Get-Date).ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'")
$hashTargets = @(
    "app\CalculoDespesas.Api.dll",
    "app\web.config",
    "app\wwwroot\index.html",
    "sql\001_initial_sqlserver.sql",
    "sql\002_logistica_operacoes_sqlserver.sql"
)

$manifestLines = @(
    "Sistema: AfixVendas",
    "Runtime: net10.0 (Release)",
    "Commit Git: $shortSha",
    "Gerado em: $utcNow",
    "Total de arquivos em app/: $($appFiles.Count)",
    "",
    "SHA-256:"
)
foreach ($rel in $hashTargets) {
    $hash = (Get-FileHash -Path (Join-Path $stageDir $rel) -Algorithm SHA256).Hash.ToLowerInvariant()
    $manifestLines += "  $hash  $rel"
}
[System.IO.File]::WriteAllText((Join-Path $stageDir "MANIFEST.txt"), ($manifestLines -join "`r`n"), $utf8NoBom)

Write-Host "5/5 Gerando e validando arquivo ZIP em $zipPath..."
Compress-Archive -Path (Join-Path $stageDir "*") -DestinationPath $zipPath -CompressionLevel Optimal

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
try {
    $entryNames = @($zip.Entries | Where-Object { $_.Length -gt 0 -or -not $_.FullName.EndsWith("/") } | ForEach-Object { $_.FullName.Replace("\", "/") })
    $esperadosZip = @(
        "LEIA-ME-TI.md",
        "MANIFEST.txt",
        "sql/001_initial_sqlserver.sql",
        "sql/002_logistica_operacoes_sqlserver.sql",
        "config/appsettings.Production.EXAMPLE.json",
        "app/CalculoDespesas.Api.dll",
        "app/web.config",
        "app/wwwroot/index.html"
    )
    foreach ($esp in $esperadosZip) {
        if ($entryNames -notcontains $esp) {
            throw "ZIP invalido: entrada esperada ausente ($esp)."
        }
    }
    $vazamentos = @($entryNames | Where-Object { $_ -match '(^|/)\.env$|appsettings\.Development\.json$|appsettings\.Production\.json$|\.db($|-)' })
    if ($vazamentos.Count -gt 0) {
        throw "ZIP invalido: arquivos proibidos encontrados: $($vazamentos -join ', ')"
    }
    $totalEntries = $entryNames.Count
} finally {
    $zip.Dispose()
}

$zipSizeMb = [Math]::Round((Get-Item $zipPath).Length / 1MB, 2)
Write-Host "PACOTE_TI_OK zip=$zipPath entries=$totalEntries sizeMB=$zipSizeMb"
