# CapturaJá

Captura de tela para Windows, leve, fica na bandeja do sistema.
Feito em C# (.NET 10, WinForms).

## O que faz

- **Print Screen** e **Win+Shift+S** abrem as opções do CapturaJá no lugar
  das do Windows (o atalho do Windows volta sozinho ao desinstalar).
- **Janela de opções** em cartão arredondado com botão **X**, ícones em cada
  ação e fechamento por Esc, X ou clique fora.
- Opções: **área** (arrastar, todos os monitores), **janela** (clicar na
  janela, com destaque dourado e tamanho) e **tela inteira**.
- Depois de capturar: imagem já vai para a área de transferência e abre a
  janela com **Copiar**, **Salvar imagem** (PNG/JPEG) e **Fechar**; o cartão
  se ajusta ao tamanho da tela para os botões ficarem sempre inteiros.
- **Gravar tela**: escolhe o monitor, resolução, fps e qualidade e grava MP4
  (H.264) com ffmpeg. Ao começar, a janela some da tela antes do primeiro
  quadro e fica apenas um **controle pequeno** (tempo + *Parar*) que **não
  entra no vídeo**; fechar/ocultar esse controle não para a gravação (parar
  também pelo menu da bandeja). Ao parar, o arquivo é finalizado primeiro e
  só depois volta o cartão com **Abrir vídeo**, **Abrir pasta**, **Descartar
  vídeo** e **Fechar**. Descartar pede confirmação e apaga o arquivo de
  verdade. Vídeos em `Vídeos\CapturaJa`.
- Ícone próprio no programa, no instalador e nos atalhos.
- **Atualização reconhecida sozinha**: confere a versão nova a cada
  30 segundos, direto no manifesto da release mais nova do GitHub (sem usar
  a API do GitHub, que tem limite de requisições), ao abrir e ao clicar na
  bandeja. Versão nova avisa na bandeja e mostra **Atualizar agora** no menu,
  sem interromper captura nem gravação em andamento e sem botão "Depois":
  com atualização esperando, Print Screen e os comandos abrem a tela de
  atualização, com as correções numeradas. Ao clicar em **Atualizar agora**,
  baixa só os arquivos novos ou alterados, confere tamanho e SHA-256 de cada
  um, instala e reabre sozinho, preservando configurações, log, capturas,
  gravações e o `ffmpeg.exe` quando ele não muda. Se falhar, aparece
  "Tentar de novo" e o aviso continua na bandeja.
- **Log só de erros** discreto em `%APPDATA%\CapturaJa\log.txt`, sem dados
  pessoais; uso normal não escreve nada, e erro repetido da checagem de
  atualização não enche o log. Menu da bandeja tem **"Abrir log"**
  e **"Copiar log"** (copia tudo com um clique para mandar pra corrigir).
- Visual executivo: botões pílula grandes, cartões arredondados, ícones
  vetoriais e ícone do app em todas as janelas.
- Instala **sem administrador** (pasta do usuário) e **inicia com o Windows**.

## Instalação

1. Baixe o instalador pequeno `CapturaJa-Setup.exe` (ou `CapturaJa-Setup-X.Y.Z.exe`) na página de releases — ele baixa a versão mais nova direto do GitHub, pelo manifesto da release, com conferência de tamanho e SHA-256, sem baixar de novo arquivo que já está igual no computador.
2. Execute e siga o instalador (visual moderno, em português).
3. Pronto: o ícone fica na bandeja e o Print Screen já é do CapturaJá.
4. Nas atualizações seguintes, o programa puxa do GitHub apenas os arquivos novos ou alterados (sem baixar o `ffmpeg.exe` de novo quando não muda).

## Desinstalação

Por **Configurações → Aplicativos** (ou LimpaApp): o desinstalador fecha o
app, **restaura o Print Screen original do Windows** (inclusive se a opção
de recorte estava ligada ou ausente) e remove tudo - programa, ícone da
inicialização e entrada de Programas e Recursos.

## Desenvolvimento

```powershell
.\Installer\build-installer.ps1
```

Gera `publish-out\` (publish single-file) e `Installer\Output\CapturaJa-Setup-<versão>.exe`.
O script baixa o ffmpeg essentials automaticamente se `ffmpeg_tmp\ffmpeg.exe`
não existir.

## Versão

2.5.1
