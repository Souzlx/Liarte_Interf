# LIARTE VNext

Nova geração do LIARTE em C#, .NET 10 e Avalonia. Fica isolada nesta pasta e convive com o aplicativo em Python, que continua sendo a versão de uso.

O módulo de Importações está completo com dados simulados: consulta, gráficos, Excel, PDF e cópias de segurança. A ligação com o Comex Stat aguarda homologação. O que está pronto e o que falta está em [docs/STATUS.md](docs/STATUS.md).

## Executar

Requisitos: Windows 10 ou 11 x64 e [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
cd vnext
dotnet run --project src/LIARTE.Desktop -- --profile demo
```

O perfil `demo` cria uma base com dados sintéticos em `%LOCALAPPDATA%\LIARTE-VNext\demo`. Sem `--profile`, o aplicativo abre o perfil de trabalho, que ainda não tem fonte habilitada e fica vazio.

## Documentos

- [Arquitetura](docs/ARCHITECTURE.md) e [decisões](docs/adr/README.md)
- [Paridade com o Python](docs/PARIDADE.md)
- [Estado atual](docs/STATUS.md) e [próximas fases](docs/ROADMAP.md)
- [Auditoria inicial](docs/AUDITORIA.md) e [evidências](docs/EVIDENCIAS.md)
- [Relatório da Fase 01 para revisão](docs/RELATORIO_FASE_01.md)
- [Como contribuir](docs/CONTRIBUTING.md)
