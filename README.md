<p align="center"><img src="assets/logo.svg" width="112" alt="Logo do LanDrop"></p>

# LanDrop

Manda fotos, arquivos, links e textos do celular para o Windows, pela rede local. Sem nuvem, sem conta e com o código todo aqui. O que chega aparece em um cartão no canto da tela, pronto para arrastar.

Feito para uso pessoal, em C# e WPF, com o visual do [MacBar](https://github.com/andrigooliveira/MacBar).

**[⬇ Baixar o LanDrop.zip](https://github.com/andrigooliveira/LanDrop/releases/latest/download/LanDrop.zip)** · ou só o [app de Android](https://github.com/andrigooliveira/LanDrop/releases/latest/download/landrop.apk)

## Instalar

1. Instale o [.NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) (x64), se ainda não tiver: o **Desktop Runtime** e o **ASP.NET Core Runtime**.
2. Baixe o `LanDrop.zip` e extraia em uma pasta sua, como `%USERPROFILE%\LanDrop`.
3. Abra o `LanDrop.exe`. Ele não tem assinatura digital, então o Windows pode avisar que o editor é desconhecido.

Para remover, desligue **Iniciar com o Windows** nos Ajustes, saia pelo ícone perto do relógio e apague a pasta. Os ajustes ficam em `%USERPROFILE%\.landrop`.

## Usar

1. Abra o `LanDrop.exe`. Se o Windows perguntar, permita o acesso à rede.
2. Aponte a câmera do celular para o QR code. Os dois precisam estar no mesmo Wi-Fi.
3. Escolha as fotos na página que abrir. Não precisa instalar nada no celular.

Os arquivos ficam em `Downloads\LanDrop`. Link e texto vão direto para a área de transferência. Clique no ícone perto do relógio para ver o QR code de novo; com o botão direito, abra os **Ajustes**: tema, cor, pasta, canto da tela, tempo, tamanho, cantos e opacidade do cartão.

### App de Android (opcional)

Com ele, o LanDrop aparece no botão **Compartilhar** de qualquer app. Ele não está na Play Store: a própria página do QR code oferece **Instalar app** e, depois, **Conectar app**.

O Android trata como desconhecido todo app de fora da loja. Em alguns países, como o Brasil, o Google também passou a limitar apps de desenvolvedores sem registro. Se o celular recusar, instale pelo cabo com `adb install landrop.apk` ou use só a página. Veja as [regras do Google](https://developer.android.com/developer-verification/guides).

## Segurança

O que o LanDrop faz:

- **Só fala com a sua rede.** Não há servidor na internet, conta, estatística de uso nem atualização automática.
- **Só envia quem leu o QR code.** Ele leva uma chave sorteada de 128 bits, conferida em cada envio. "Trocar código" desconecta todos os celulares.
- **Só recebe.** Pela rede não dá para listar, ler nem apagar arquivos do PC.
- **Nomes de arquivo são limpos** antes de gravar: ninguém escreve fora da pasta escolhida nem por cima do que já existe.
- **O app de Android pede uma única permissão**, a de rede, e só lê o que você compartilhar com ele. Ele só se conecta a endereços de rede local e pergunta antes.

O que ele **não** faz:

- **Não criptografa o envio.** Quem estiver na mesma rede e souber capturar o tráfego pode ver os arquivos e a chave. Use em redes de confiança, nunca em Wi-Fi público.
- **Não verifica vírus.** Trate o que chega como qualquer download.

Onde conferir: o servidor e a chave estão em `Server.cs`, a gravação em `Inbox.cs`, a página em `celular.html` e o app em `android/src`.

## Compilar

**Windows**, com o [SDK do .NET 11](https://dotnet.microsoft.com/download). Sem bibliotecas de terceiros:

```powershell
dotnet build -c Release
```

**Android**, com um JDK (`JAVA_HOME`) e o SDK do Android em `%USERPROFILE%\Android\Sdk` (`platforms;android-36` e `build-tools;36.1.0`). Sem Gradle e sem bibliotecas:

```powershell
powershell -ExecutionPolicy Bypass -File android\compilar.ps1
dotnet build -c Release
```

O primeiro comando gera `android\landrop.apk`; o segundo o põe ao lado do `LanDrop.exe`, e a página passa a oferecê-lo. O APK é assinado com uma chave criada no seu PC, que fica fora do repositório. Guarde uma cópia: sem ela, é preciso desinstalar o app para atualizar.

## Testar

```powershell
dotnet run --project testes
bin\Release\LanDrop.exe --teste C:\alguma\pasta
```

`--teste` atende só neste PC, na porta 47801, e guarda tudo na pasta indicada. Só nesse modo existem os endereços `/teste/...`, que mudam ajustes e fotografam as janelas (`Snapshots.cs`).

## Arquivos

| Arquivo | O que faz |
|---|---|
| `Program.cs`, `Tray.cs` | Início, instância única e ícone perto do relógio |
| `Server.cs`, `Inbox.cs` | Servidor local, chave de acesso e gravação |
| `Card.cs` | Cartão de chegada |
| `PairWindow.cs`, `Qr.cs` | Janela de conexão e QR code |
| `Settings.cs`, `SettingsWindow.xaml` | Ajustes, em `%USERPROFILE%\.landrop` |
| `Theme.cs`, `Theme.xaml`, `Icons.cs`, `Ui.cs` | Visual herdado do MacBar |
| `celular.html` | Página aberta no celular |
| `android/` | App de Android |

## Licença

[MIT](LICENSE).
