# LIARTE

[![Testes da aplicação](https://github.com/Souzlx/Liarte_Interf/actions/workflows/tests.yml/badge.svg?branch=main)](https://github.com/Souzlx/Liarte_Interf/actions/workflows/tests.yml)
[![LIARTE VNext](https://github.com/Souzlx/Liarte_Interf/actions/workflows/vnext.yml/badge.svg?branch=main)](https://github.com/Souzlx/Liarte_Interf/actions/workflows/vnext.yml)
[![Organização do repositório](https://github.com/Souzlx/Liarte_Interf/actions/workflows/repository.yml/badge.svg?branch=main)](https://github.com/Souzlx/Liarte_Interf/actions/workflows/repository.yml)

Aplicativo para Windows que analisa as importações brasileiras, com os dados públicos do Comex Stat, e o estoque de produtos a partir de uma base local.

![Resumo das importações no LIARTE 6, com dados de demonstração](vnext/docs/evidencias/resumo-claro.png)

*LIARTE 6 com dados de demonstração.*

## Baixar

| | Versão | Para quem | Download |
| --- | --- | --- | --- |
| **LIARTE 5** | [5.3.1](https://github.com/Souzlx/Liarte_Interf/releases/tag/v5.3.1), estável | Uso diário | [Instalador](https://github.com/Souzlx/Liarte_Interf/releases/download/v5.3.1/LIARTE_Desktop_5.3.1_Setup.exe) · [Portátil](https://github.com/Souzlx/Liarte_Interf/releases/download/v5.3.1/LIARTE_Desktop_5.3.1_Windows_x64.zip) |
| **LIARTE 6** | [6.0.0-beta.13](https://github.com/Souzlx/Liarte_Interf/releases/tag/v6.0.0-beta.13), prévia | Quem quer testar a nova geração | [Instalador](https://github.com/Souzlx/Liarte_Interf/releases/download/v6.0.0-beta.13/LiarteApp-win-Setup.exe) · [Portátil](https://github.com/Souzlx/Liarte_Interf/releases/download/v6.0.0-beta.13/LiarteApp-win-Portable.zip) |

As duas podem ficar instaladas no mesmo computador, com dados separados. Não é preciso instalar Python nem .NET. O instalador do LIARTE 6 ainda não tem assinatura digital, então o Windows mostra um aviso ao abri-lo.

Versões anteriores, notas e checksums estão em [Releases](https://github.com/Souzlx/Liarte_Interf/releases). Para instalar ou atualizar o LIARTE 5, siga o [guia da 5.3.1](docs/INSTALACAO_531.md).

## O que cada versão faz

| | LIARTE 5 | LIARTE 6 |
| --- | --- | --- |
| Importações do Comex Stat | Consulta à API a cada pedido | Base local desde 1997, atualizada pelo aplicativo |
| Estoque | Panorama, análise mensal, produtos e alertas | Resumo, posições, produtos, comparação e alertas, com a base `.liarte` do LIARTE 5 |
| Lia, a assistente | Não tem | Responde perguntas em português sobre Importações, sem enviar nada para fora |
| Exportação | Excel, PDF e projeto Power BI | Excel e PDF |
| Atualização | Instalador novo a cada versão | Automática |

O estoque vem de uma base local; não há sincronização com o ERP. A base não informa a idade física dos lotes. Consulte os [guias de análise](docs/README.md#estoque-e-produtos) antes de comparar indicadores.

## Documentação

| Preciso de… | LIARTE 5 | LIARTE 6 |
| --- | --- | --- |
| Aprender a usar | [Guia da interface](docs/GUIA_INTERFACE_MODULAR.md) | [Guia de uso](vnext/docs/GUIA_DE_USO.md) |
| Ver o que está pronto e o que falta | [Estado](docs/STATUS.md) | [Estado](vnext/docs/STATUS.md) e [próximas fases](vnext/docs/ROADMAP.md) |
| Entender o código | [Arquitetura](docs/ARQUITETURA.md) | [Arquitetura](vnext/docs/ARCHITECTURE.md) e [decisões](vnext/docs/adr/README.md) |
| Contribuir | [Guia](CONTRIBUTING.md) e [organização do repositório](docs/GOVERNANCA_REPOSITORIO.md) | [Guia](vnext/docs/CONTRIBUTING.md) e [processos](vnext/docs/PROCESSOS.md) |
| Ver o que mudou | [Notas por versão](docs/README.md#releases-e-evidências) | [Histórico de versões](vnext/CHANGELOG.md) |
| Conferir testes e medições | [Evidências por versão](docs/README.md#releases-e-evidências) | [Evidências](vnext/docs/EVIDENCIAS.md) e [paridade com o LIARTE 5](vnext/docs/PARIDADE.md) |

Índices completos: [LIARTE 5](docs/README.md) e [LIARTE 6](vnext/docs/README.md). O que está aberto ou aguarda decisão está em [Trabalho em aberto](docs/TRABALHO_EM_ABERTO.md). Para pedir ajuda ou relatar um problema, veja [Suporte](SUPPORT.md).

## Desenvolver

### LIARTE 5: Python e Qt Quick

CPython **3.11–3.14 de 64 bits**. No PowerShell, na raiz do clone:

```powershell
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements-build.txt
.\.venv\Scripts\python.exe iniciar.py --profile-dir .liarte-dev-profile --demo
```

Para testar:

```powershell
.\.venv\Scripts\python.exe verificar.py --headless --volume
```

O [guia de desenvolvimento no Windows](docs/DESENVOLVIMENTO_LOCAL_WINDOWS.md) detalha as ferramentas. `CRIAR_EXECUTAVEL.cmd` gera o portátil e `CRIAR_INSTALADOR.cmd`, o instalador.

### LIARTE 6: C#, .NET 10 e Avalonia

```powershell
cd vnext
dotnet run --project src/LIARTE.Desktop -- --profile demo
```

Os testes e o empacotamento estão no [guia do LIARTE 6](vnext/docs/CONTRIBUTING.md).

Use dados sintéticos nos dois. Bases da empresa, credenciais e logs não entram no repositório.

## Estrutura

| Caminho | Conteúdo |
| --- | --- |
| `src/`, `tests/`, `tools/` | LIARTE 5: código, testes e ferramentas |
| `docs/` | Guias e evidências do LIARTE 5, com [índice histórico](docs/archive/README.md) |
| `vnext/` | LIARTE 6: código, testes, ferramentas e documentação próprios |
| `exemplos/`, `third_party/` | Exemplos, licenças e avisos de terceiros |

## Licenças e distribuição

Os termos e avisos dos componentes estão em [docs/LICENCAS.md](docs/LICENCAS.md) e `third_party/`. Este repositório não atribui uma licença open source às regras LIARTE; a política de distribuição é definida pela empresa.
