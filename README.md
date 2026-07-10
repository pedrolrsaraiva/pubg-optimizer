# PUBG Optimizer

Aplicativo Windows que prepara uma sessão temporária de jogo, abre o PUBG pela Steam e restaura o estado anterior do computador quando o jogo fecha.

> Projeto independente, sem vínculo com KRAFTON, PUBG Studios, Valve ou BattlEye. PUBG e demais marcas pertencem aos seus respectivos proprietários.

## Recursos

- Seleção automática das resoluções e frequências informadas pelo driver.
- Perfis **Seguro**, **Equilibrado**, **Agressivo** e **Personalizado**.
- Plano de energia de desempenho durante a sessão, quando necessário.
- Prioridade Alta para o processo principal do PUBG.
- Pausa opcional de SysMain e Windows Update.
- Encerramento opcional de processos de fundo.
- Inicialização pelo protocolo oficial da Steam (`steam://rungameid/578080`).
- Ícone na bandeja e log local.
- Restauração de resolução, Hz, serviços e plano de energia.
- Recuperação de uma sessão interrompida na próxima abertura.

## Instalação

Baixe o pacote mais recente na página de [Releases](../../releases/latest), extraia o `.zip` e execute `PUBG Optimizer.exe`.

O executável ainda não possui assinatura digital. O Windows SmartScreen pode solicitar confirmação na primeira execução.

## Uso recomendado

1. Comece com o perfil **Equilibrado**.
2. Escolha a resolução e frequência desejadas.
3. Clique em **Otimizar e jogar**.
4. Autorize o UAC somente quando uma opção que controla serviços estiver marcada.
5. Ao fechar o PUBG, aguarde a mensagem de restauração.

### Sobre o modo agressivo

A opção que fecha subprocessos `TslGame` foi mantida por compatibilidade com o script original. Ela pode provocar crash ou interferir com componentes do BattlEye. Se houver instabilidade, desative **Fechar subprocessos TslGame**.

Processos de fundo encerrados pelo aplicativo não são reabertos automaticamente.

## Privacidade

O aplicativo não envia telemetria nem dados pela internet. Configurações, estado de recuperação e logs são armazenados apenas em:

```text
%LOCALAPPDATA%\PubgOptimizer
```

Esses arquivos não devem ser publicados ao abrir uma issue, a menos que sejam revisados antes.

## Compilação

Requisitos:

- Windows 10 ou 11;
- .NET Framework 4.8 Developer Pack ou compilador C# incluído no Windows;
- PowerShell 5.1 ou superior.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

O executável será criado em `dist\PUBG Optimizer.exe`.

## Estrutura

```text
src/                Código C# e projeto WinForms
.github/workflows/  Compilação automática
build.ps1           Compilação local
```

## Estado do projeto

Esta é uma primeira versão experimental. Antes de usar o perfil agressivo, feche documentos importantes e confirme que não há sincronizações em andamento.

O repositório é disponibilizado para estudo e uso pessoal. Uma licença poderá ser definida em uma versão futura.
