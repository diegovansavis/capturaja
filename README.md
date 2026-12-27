# CapturaJá

Captura de tela para Windows, leve, fica na bandeja do sistema.
Feito em C# (.NET 10, WinForms).

## O que faz

- **Print Screen** e **Win+Shift+S** abrem as opções do CapturaJá no lugar
  das do Windows (o atalho do Windows volta sozinho ao desinstalar).
- Opções: **área** (arrastar, todos os monitores), **janela** (clicar na
  janela, com destaque dourado) e **tela inteira**.
- Depois de capturar: imagem já vai para a área de transferência e abre a
  janela com **Copiar**, **Salvar imagem** (PNG/JPEG) e **Fechar**.
- **Gravar tela**: escolhe o monitor e grava MP4 (H.264) com ffmpeg,
  botão Parar finaliza o arquivo certinho. Vídeos em `Vídeos\CapturaJa`.
- Ícone próprio no programa, no instalador e nos atalhos.
- **Atualização automática**: confere releases do GitHub sozinho
  (a cada 15 min, ao clicar na bandeja e ao abrir). Versão nova bloqueia
  com "Atualizar agora" — sem "Depois" — baixa, confere SHA-256 e instala
  por cima em silêncio.
- **Log de erros** discreto em `%APPDATA%\CapturaJa\log.txt`, sem dados
  pessoais. Menu da bandeja tem **"Abrir log"** e **"Copiar log"** (copia
  tudo com um clique para mandar pra corrigir).
- Visual executivo: botões pílula grandes, cartões arredondados e ícone em
  todas as janelas.
- Instala **sem administrador** (pasta do usuário) e **inicia com o Windows**.

## Instalação

1. Baixe `CapturaJa-Setup-X.Y.Z.exe` na página de releases.
2. Execute e siga o instalador (visual moderno, em português).
3. Pronto: o ícone fica na bandeja e o Print Screen já é do CapturaJá.

## Desinstalação

Por **Configurações → Aplicativos** (ou LimpaApp): o desinstalador fecha o
app, **restaura o Print Screen original do Windows** (inclusive se a opção
de recorte estava ligada ou ausente) e remove tudo — programa, ícone da
inicialização e entrada de Programas e Recursos.

## Desenvolvimento

```powershell
.\Installer\build-installer.ps1
```

Gera `publish-out\` (publish single-file) e `Installer\Output\CapturaJa-Setup-<versão>.exe`.
O script baixa o ffmpeg essentials automaticamente se `ffmpeg_tmp\ffmpeg.exe`
não existir.

## Versão

2.0.3
