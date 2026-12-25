<p align="center"><img src="assets/logo.svg" width="112" alt="Logo do LanDrop"></p>

# LanDrop

Manda fotos, arquivos, links e textos do celular para o Windows, pela rede local, e do Windows para o app de Android. Sem nuvem, sem conta e com o código todo aqui. O que chega aparece em um cartão no canto da tela, pronto para arrastar.

Feito para uso pessoal, em C# e WPF, com o visual do [MacBar](https://github.com/andrigooliveira/MacBar).

**[⬇ Baixar o instalador](https://github.com/andrigooliveira/LanDrop/releases/latest/download/LanDrop-Instalador.exe)** · ou o [zip](https://github.com/andrigooliveira/LanDrop/releases/latest/download/LanDrop.zip) · ou só o [app de Android](https://github.com/andrigooliveira/LanDrop/releases/latest/download/landrop.apk)

## Instalar

Abra o `LanDrop-Instalador.exe`. Ele não tem assinatura digital, então o Windows pode avisar que o editor é desconhecido. Se faltar o .NET 11, ele baixa da Microsoft as partes necessárias. O LanDrop fica na sua conta e não pede administrador; só o .NET pede.

O LanDrop fala português, inglês, espanhol, francês, chinês, japonês e russo. Ele começa na língua do Windows; dá para trocar nas bandeiras do instalador ou em Ajustes → Geral. A página e o app seguem a língua do celular.

Para remover, use **Aplicativos instalados** no Windows. Os ajustes ficam em `%USERPROFILE%\.landrop`, e a remoção pergunta se deve apagá-los.

Prefere o zip? Instale o [.NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) (x64), o **Desktop Runtime** e o **ASP.NET Core Runtime**, e extraia em uma pasta sua.

### Atualizações

O LanDrop procura uma versão nova no GitHub a cada seis horas e se atualiza quando não há envio nem janela aberta. Dá para desligar isso nos Ajustes. O app de Android avisa quando o PC tem uma versão nova dele: toque em **Atualizar** e o navegador a baixa do próprio PC, não da internet.

## Usar

1. Abra o `LanDrop.exe`. Se o Windows perguntar, permita o acesso à rede.
2. Aponte a câmera do celular para o QR code. Os dois precisam estar no mesmo Wi-Fi.
3. Escolha as fotos na página que abrir. Não precisa instalar nada no celular.

Os arquivos ficam em `Downloads\LanDrop`. Se chegar um só, clique no cartão para abrir. Link e texto vão direto para a área de transferência. Clique no ícone perto do relógio para ver os dispositivos e os arquivos recentes, recebidos e enviados; enquanto não houver um celular com o app conectado, o clique mostra o QR code. Para conectar outro, use **Adicionar**. Um som avisa quando algo chega, no PC e no app; no celular, ele segue o volume das notificações. Em **Configurações** ficam o idioma, o tema, a cor, a pasta, o som e o cartão: canto da tela, tempo, tamanho, cantos, contorno e fundo, que pode ser liso, de vidro ou Liquid Glass (Windows 11).

### App de Android (opcional)

Com ele, o LanDrop aparece no botão **Compartilhar** de qualquer app, o envio é criptografado e o celular acha o PC sozinho quando o endereço dele muda na rede. A página não consegue fazer isso: nela, leia o QR code de novo. Ele não está na Play Store: a própria página do QR code oferece **Instalar app**.

- **Conectar:** abra o app e toque em **Procurar PCs**. Escolha o seu, confira se o mesmo número aparece no celular e no PC e confirme nos dois. O **Conectar app** da página também funciona.
- **Do PC para o celular:** clique com o botão direito no ícone perto do relógio e escolha **Enviar para o celular…**. O celular recebe enquanto o app estiver aberto e guarda em `Downloads/LanDrop`. Com o app fechado, os arquivos esperam até você abri-lo ou fechar o LanDrop do PC.
- **Dispositivos conhecidos:** o app lista os PCs, e os Ajustes do PC listam os celulares. Remover um não afeta os outros.

O Android trata como desconhecido todo app de fora da loja. Em alguns países, como o Brasil, o Google também passou a limitar apps de desenvolvedores sem registro. Se o celular recusar, instale pelo cabo com `adb install landrop.apk` ou use só a página. Veja as [regras do Google](https://developer.android.com/developer-verification/guides).

## Segurança

O que o LanDrop faz:

- **Só fala com a sua rede**, com uma exceção: o PC consulta o GitHub para saber se há versão nova. Não há servidor nosso, conta nem estatística de uso.
- **O app de Android envia criptografado de ponta a ponta**, do celular ao PC, por TLS. O PC prova que conhece a chave do QR code e qual é o certificado dele; o app só aceita aquele certificado e nunca volta para uma ligação aberta. A chave só viaja dentro dessa ligação.
- **Atualização do PC é assinada.** O LanDrop só instala um pacote assinado com uma chave que não fica no GitHub. No celular, o Android só aceita um app assinado com a mesma chave do anterior.
- **Só envia quem você deixou.** Quem leu o QR code, que leva uma chave sorteada de 128 bits, ou quem você aceitou na busca. No app, cada celular tem a própria chave. "Trocar código" desconecta todos.
- **A busca não confia na rede.** O número das duas telas sai do certificado do PC e de sorteios dos dois lados. Se alguém tentar se passar pelo PC, os números saem diferentes: por isso, confira antes de confirmar. Qualquer um na rede pode ver o nome do PC na busca; dá para desligar isso nos Ajustes.
- **Só sai do PC o que você escolheu**, e só para o celular escolhido. Pela rede não dá para listar, ler nem apagar outros arquivos.
- **A lista de recentes fica só no PC**, com o nome, o lugar e o aparelho de cada arquivo. Dá para limpá-la, e isso não apaga os arquivos.
- **Nomes de arquivo são limpos** antes de gravar: ninguém escreve fora da pasta escolhida nem por cima do que já existe.
- **O app de Android pede uma única permissão**, a de rede, e só lê o que você compartilhar com ele. Ele só se conecta a endereços de rede local e pergunta antes. Para achar os PCs, bate na porta do LanDrop nos aparelhos da sua rede.

O que ele **não** faz:

- **Não criptografa o que vai pela página do navegador.** Ela é aberta por HTTP comum: quem estiver na mesma rede e souber capturar o tráfego pode ver esses arquivos, copiar o código da página e enviar coisas ao PC, ou alterar a página. Use-a só em redes de confiança e, para o resto, use o app.
- **Não verifica vírus.** Trate o que chega como qualquer download.

Onde conferir: o servidor e a chave estão em `Server.cs`, a criptografia do app em `Wire.java` e `Identity.cs`, a busca do PC em `Beacon.cs` e `Finder.java`, a confirmação pelo número em `Meeting.cs` e `Meet.java`, as chaves de cada celular em `Devices.cs`, o envio ao celular em `Outbox.cs` e `Receiver.java`, a atualização do PC em `Updater.cs`, a gravação em `Inbox.cs`, a página em `celular.html` e o app em `android/src`.

## Compilar

**Windows**, com o [SDK do .NET 11](https://dotnet.microsoft.com/download). Sem bibliotecas de terceiros:

```powershell
dotnet build -c Release
```

**Android**, com um JDK (`JAVA_HOME`) e o SDK do Android em `%USERPROFILE%\Android\Sdk` (`platforms;android-36` e `build-tools;36.1.0`). Sem Gradle e sem bibliotecas:

```powershell
cd android
$bt = "$env:USERPROFILE\Android\Sdk\build-tools\36.1.0"; $jar = "$env:USERPROFILE\Android\Sdk\platforms\android-36\android.jar"; $jdk = "$env:JAVA_HOME\bin"
mkdir obj\gen, obj\classes, obj\dex, obj\assets
copy ..\idiomas\textos.txt obj\assets
& "$bt\aapt2.exe" compile --dir res -o obj\res.zip
& "$bt\aapt2.exe" link -o obj\base.apk -I $jar --manifest AndroidManifest.xml --java obj\gen -A obj\assets --min-sdk-version 29 --target-sdk-version 36 --version-code 400 --version-name 0.4.0 obj\res.zip
& "$jdk\javac.exe" -encoding UTF-8 -source 8 -target 8 -bootclasspath "$jar;$bt\core-lambda-stubs.jar" -d obj\classes (dir src, obj\gen -Recurse -Filter *.java).FullName
& "$jdk\java.exe" -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --release --min-api 29 --lib $jar --output obj\dex (dir obj\classes -Recurse -Filter *.class).FullName
& "$jdk\jar.exe" --update --no-manifest --file obj\base.apk -C obj\dex classes.dex
& "$bt\zipalign.exe" -f 4 obj\base.apk obj\pronto.apk
& "$jdk\java.exe" -jar "$bt\lib\apksigner.jar" sign --ks landrop-dev.keystore --ks-pass pass:landrop-dev --out landrop.apk obj\pronto.apk
```

O `--version-code` acompanha a versão do `LanDrop.csproj`: 0.4.0 vira 400. Na primeira vez, crie antes a chave que assina o app:

```powershell
& "$env:JAVA_HOME\bin\keytool.exe" -genkeypair -keystore landrop-dev.keystore -storepass landrop-dev -alias landrop -keyalg RSA -keysize 2048 -validity 10000 -dname 'CN=LanDrop dev'
```

Ela fica fora do repositório. Guarde uma cópia: sem ela, é preciso desinstalar o app para atualizar. Com o `android\landrop.apk` pronto, `dotnet build -c Release` o põe ao lado do `LanDrop.exe`, e a página passa a oferecê-lo.

## Testar

```powershell
dotnet run --project testes
bin\Release\LanDrop.exe --teste C:\alguma\pasta
```

Os testes também acusam texto sem tradução: escreva em português no código, com `Tr("…")` (`tr("…")` na página e no app), e acrescente a linha em `idiomas/textos.txt`.

`--teste` atende só neste PC, na porta 47801, e guarda tudo na pasta indicada. Só nesse modo existem os endereços `/teste/...`, que mudam ajustes e fotografam as janelas (`Snapshots.cs`).

## Arquivos

| Arquivo | O que faz |
|---|---|
| `Program.cs`, `Tray.cs` | Início, instância única e ícone perto do relógio |
| `Server.cs`, `Inbox.cs` | Servidor local, chave de acesso e gravação |
| `Identity.cs`, `Beacon.cs` | Certificado do PC e resposta ao celular que o procura |
| `Updater.cs` | Atualização |
| `instalador/` | Instalador e desinstalador |
| `Card.cs` | Cartão de chegada |
| `HomeWindow.cs`, `Recent.cs` | Tela do clique no ícone e arquivos recentes |
| `idiomas/` | Traduções do PC, do instalador, da página e do app |
| `PairWindow.cs`, `Qr.cs` | Janela de conexão e QR code |
| `Meeting.cs`, `AskWindow.cs`, `Devices.cs` | Conexão pela busca e celulares conhecidos |
| `Outbox.cs`, `SendWindow.cs` | Envio do PC para o celular |
| `Settings.cs`, `SettingsWindow.xaml` | Ajustes, em `%USERPROFILE%\.landrop` |
| `Theme.cs`, `Theme.xaml`, `Icons.cs`, `Ui.cs` | Visual herdado do MacBar |
| `Glass*.cs`, `Glass.hlsl`, `Native.cs` | Vidro e Liquid Glass, do MacBar (ver `AVISOS.md`) |
| `celular.html` | Página aberta no celular |
| `android/` | App de Android |

## Licença

[MIT](LICENSE).
