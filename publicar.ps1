# Publica uma versao nova no GitHub: .\publicar.ps1 1.0.1 "O que mudou". Com -Montar, so prepara os arquivos
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version, [Parameter(Mandatory)][string]$Notes, [switch]$Montar, [string]$Saida)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Invoke-Step([scriptblock]$Step) { & $Step; if ($LASTEXITCODE -ne 0) { throw "Falhou: $Step" } }

if (git tag --list "v$Version") { throw "A versao $Version ja existe." }
# Fora do repositorio de proposito. Sem elas, quem ja tem o LanDrop nao consegue atualizar.
foreach ($k in "atualizacoes.pem", "android\landrop-dev.keystore") { if (-not (Test-Path $k)) { throw "Falta a chave $k." } }
$project = Join-Path $PSScriptRoot 'LanDrop.csproj'
$text = [IO.File]::ReadAllText($project) -replace '<Version>[^<]*</Version>', "<Version>$Version</Version>"
[IO.File]::WriteAllText($project, $text)

$out = if ($Saida) { $Saida } else { Join-Path ([IO.Path]::GetTempPath()) "LanDrop-$Version-$(Get-Random)" }
# O app de Android primeiro: ele vai dentro do pacote do Windows.
Invoke-Step { powershell -NoProfile -ExecutionPolicy Bypass -File android\compilar.ps1 }
New-Item -ItemType Directory "$out\app" | Out-Null
# OutDir a parte: a pasta bin fica travada enquanto o LanDrop estiver aberto.
Invoke-Step { dotnet publish $project -c Release --no-self-contained -p:DebugType=none "-p:OutDir=$out/bin/" -o "$out\app" }
Remove-Item "$out\app\*.pdb"
Copy-Item LICENSE "$out\app"
# O mesmo projeto vira o Desinstalar.exe, que vai no pacote, e o instalador, que leva o pacote dentro.
$setup = Join-Path $PSScriptRoot 'instalador\Instalador.csproj'
Invoke-Step { dotnet build $setup -c Release "-p:Version=$Version" "-p:BaseIntermediateOutputPath=$out/obj1/" "-p:OutDir=$out/desinstalar/" }
Copy-Item "$out\desinstalar\Desinstalar.exe" "$out\app"
# O desinstalador so apaga o que estiver nesta lista.
$files = Get-ChildItem "$out\app" -Recurse -File | ForEach-Object { $_.FullName.Substring("$out\app\".Length) }
[IO.File]::WriteAllLines("$out\app\arquivos.txt", [string[]]$files)
Compress-Archive "$out\app\*" "$out\LanDrop.zip"
Invoke-Step { dotnet build $setup -c Release "-p:Version=$Version" "-p:Pacote=$out\LanDrop.zip" "-p:BaseIntermediateOutputPath=$out/obj2/" "-p:OutDir=$out/instalar/" }
# E por este arquivo que o app descobre a versao nova.
$hash = (Get-FileHash "$out\LanDrop.zip" -Algorithm SHA256).Hash.ToLower()
$sign = dotnet run --project testes -c Release -- assinar "$PSScriptRoot\atualizacoes.pem" $Version $hash
if ($LASTEXITCODE -ne 0 -or -not $sign) { throw 'Falhou: assinatura' }
$info = [ordered]@{ versao = $Version; notas = $Notes; sha256 = $hash; assinatura = "$sign".Trim() }
[IO.File]::WriteAllText("$out\versao.json", ($info | ConvertTo-Json))

Copy-Item android\landrop.apk "$out\landrop.apk"
if ($Montar) { Write-Output "Pronto em $out"; exit 0 }

# So o que ja esta no repositorio: arquivo novo precisa de um "git add" antes.
Invoke-Step { git add -u }
git diff --cached --quiet
if ($LASTEXITCODE -ne 0) { Invoke-Step { git commit -m "Versao $Version" } }
Invoke-Step { git tag "v$Version" }
Invoke-Step { git push origin main "v$Version" }
[IO.File]::WriteAllText("$out\notas.md", $Notes)
Invoke-Step { gh release create "v$Version" "$out\instalar\LanDrop-Instalador.exe" "$out\LanDrop.zip" "$out\landrop.apk" "$out\versao.json" --verify-tag --title "LanDrop $Version" --notes-file "$out\notas.md" }
