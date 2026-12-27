# LIARTE VNext

Nova geração do LIARTE em C#, .NET 10 e Avalonia. Fica isolada nesta pasta e convive com o aplicativo em Python, que continua sendo a versão de uso.

O módulo de Importações está completo: dados do Comex Stat, consulta, gráficos, Excel, PDF e cópias de segurança. O de Estoque tem a primeira entrega: posição, desempenho por produto, comparação de meses, alertas e Excel. O Assistente responde perguntas em português sobre Importações. O que está pronto e o que falta está em [docs/STATUS.md](docs/STATUS.md).

## Instalar

Baixe `LiarteApp-win-Setup.exe` da prévia mais recente em [Releases](https://github.com/Souzlx/Liarte_Interf/releases). Não é preciso instalar o .NET nem ter acesso de administrador. O instalador ainda não tem assinatura digital, então o Windows mostra um aviso. As próximas versões chegam pelo próprio aplicativo.

## Executar pelo código

Requisitos: Windows 10 ou 11 x64 e [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
cd vnext
dotnet run --project src/LIARTE.Desktop -- --profile demo
```

O perfil `demo` cria uma base com dados sintéticos em `%LOCALAPPDATA%\LIARTE-VNext\demo`. Sem `--profile`, o aplicativo abre o perfil de trabalho e baixa os dados do Comex Stat desde 1997, o que leva cerca de 4 minutos na primeira vez.

## Documentos

- [Arquitetura](docs/ARCHITECTURE.md) e [decisões](docs/adr/README.md)
- [Paridade com o Python](docs/PARIDADE.md)
- [Estado atual](docs/STATUS.md) e [próximas fases](docs/ROADMAP.md)
- [Auditoria inicial](docs/AUDITORIA.md) e [evidências](docs/EVIDENCIAS.md)
- [Relatório da Fase 01 para revisão](docs/RELATORIO_FASE_01.md)
- [Como contribuir](docs/CONTRIBUTING.md)
