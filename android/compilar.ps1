# Gera android\landrop.apk so com o SDK, sem Gradle.
param([string]$Sdk = "$env:USERPROFILE\Android\Sdk")
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$bt = "$Sdk\build-tools\36.1.0"; $jar = "$Sdk\platforms\android-36\android.jar"; $jdk = "$env:JAVA_HOME\bin"
$key = "$PSScriptRoot\landrop-dev.keystore"
# A mesma versao do PC: 0.2.1 vira 201, que e como o Updater.cs a anuncia.
$version = ([regex]'<Version>(.*?)</Version>').Match([IO.File]::ReadAllText("$PSScriptRoot\..\LanDrop.csproj")).Groups[1].Value
$v = [version]$version; $code = $v.Major * 10000 + $v.Minor * 100 + $v.Build
function Step([string]$what) { if ($LASTEXITCODE) { throw "Falhou: $what" } }

if (Test-Path obj) { Remove-Item obj -Recurse -Force -Confirm:$false }
New-Item -ItemType Directory obj\gen, obj\classes, obj\dex | Out-Null
& "$bt\aapt2.exe" compile --dir res -o obj\res.zip; Step 'recursos'
& "$bt\aapt2.exe" link -o obj\base.apk -I $jar --manifest AndroidManifest.xml --java obj\gen --min-sdk-version 29 --target-sdk-version 36 --version-code $code --version-name $version obj\res.zip; Step 'manifesto'
$src = Get-ChildItem src, obj\gen -Recurse -Filter *.java | ForEach-Object FullName
& "$jdk\javac.exe" -encoding UTF-8 -source 8 -target 8 -Xlint:-options -nowarn -bootclasspath "$jar;$bt\core-lambda-stubs.jar" -d obj\classes $src; Step 'codigo'
$classes = Get-ChildItem obj\classes -Recurse -Filter *.class | ForEach-Object FullName
& "$jdk\java.exe" -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --release --min-api 29 --lib $jar --output obj\dex $classes; Step 'dex'
& "$jdk\jar.exe" --update --no-manifest --file obj\base.apk -C obj\dex classes.dex; Step 'pacote'
& "$bt\zipalign.exe" -f 4 obj\base.apk obj\pronto.apk; Step 'alinhamento'
if (-not (Test-Path $key)) {
    # Chave so de desenvolvimento. Se ela se perder, o app antigo precisa ser desinstalado antes de atualizar.
    & "$jdk\keytool.exe" -genkeypair -keystore $key -storepass landrop-dev -alias landrop -keyalg RSA -keysize 2048 -validity 10000 -dname 'CN=LanDrop dev'; Step 'chave'
}
& "$jdk\java.exe" -jar "$bt\lib\apksigner.jar" sign --ks $key --ks-pass pass:landrop-dev --out landrop.apk obj\pronto.apk; Step 'assinatura'
Remove-Item landrop.apk.idsig -ErrorAction SilentlyContinue
exit 0
