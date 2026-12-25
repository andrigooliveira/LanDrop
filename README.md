<p align="center"><img src="assets/logo.svg" width="112" alt="Logo do LanDrop"></p>

# LanDrop

Manda fotos, arquivos, links e textos do celular para o Windows, pela rede local, e do Windows para o app de Android. Sem nuvem, sem conta e com o código todo aqui. O que chega aparece em um cartão no canto da tela, pronto para arrastar.

Feito para uso pessoal, em C# e WPF, com o visual do [MacBar](https://github.com/andrigooliveira/MacBar).

**[⬇ Baixar o instalador](https://github.com/andrigooliveira/LanDrop/releases/latest/download/LanDrop-Instalador.exe)** · ou o [zip](https://github.com/andrigooliveira/LanDrop/releases/latest/download/LanDrop.zip) · ou só o [app de Android](https://github.com/andrigooliveira/LanDrop/releases/latest/download/landrop.apk)

## Instalar

Abra o `LanDrop-Instalador.exe`. Ele não tem assinatura digital, então o Windows pode avisar que o editor é desconhecido. Se faltar o .NET 11, ele baixa da Microsoft as partes necessárias. O LanDrop fica na sua conta e não pede administrador; só o .NET pede.

Para remover, use **Aplicativos instalados** no Windows. Os ajustes ficam em `%USERPROFILE%\.landrop`, e a remoção pergunta se deve apagá-los.

Prefere o zip? Instale o [.NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) (x64), o **Desktop Runtime** e o **ASP.NET Core Runtime**, e extraia em uma pasta sua.

### Atualizações

O LanDrop procura uma versão nova no GitHub a cada seis horas e se atualiza quando não há envio nem janela aberta. Dá para desligar isso nos Ajustes. O app de Android avisa quando o PC tem uma versão nova dele: toque em **Atualizar** e o navegador a baixa do próprio PC, não da internet.

## Usar

1. Abra o `LanDrop.exe`. Se o Windows perguntar, permita o acesso à rede.
2. Aponte a câmera do celular para o QR code. Os dois precisam estar no mesmo Wi-Fi.
3. Escolha as fotos na página que abrir. Não precisa instalar nada no celular.

Os arquivos ficam em `Downloads\LanDrop`. Se chegar um só, clique no cartão para abrir. Link e texto vão direto para a área de transferência. Clique no ícone perto do relógio para ver o QR code de novo; com o botão direito, abra os **Ajustes**: tema, cor, pasta, canto da tela, tempo, tamanho, cantos, contorno e fundo do cartão, que pode ser liso, de vidro ou Liquid Glass (Windows 11).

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
powershell -ExecutionPolicy Bypass -File android\compilar.ps1
dotnet build -c Release
```

O primeiro comando gera `android\landrop.apk`; o segundo o põe ao lado do `LanDrop.exe`, e a página passa a oferecê-lo. O APK é assinado com uma chave criada no seu PC, que fica fora do repositório. Guarde uma cópia: sem ela, é preciso desinstalar o app para atualizar. Para publicar, `publicar.ps1` usa também `atualizacoes.pem`, a chave que assina as atualizações do PC.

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
| `Identity.cs`, `Beacon.cs` | Certificado do PC e resposta ao celular que o procura |
| `Updater.cs`, `publicar.ps1` | Atualização e publicação |
| `instalador/` | Instalador e desinstalador |
| `Card.cs` | Cartão de chegada |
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
