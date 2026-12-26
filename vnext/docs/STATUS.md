# Estado atual

Fase 01, em 26/12/2026. Em revisão na branch `feat/vnext-foundation`, sem merge na `main`.

## Pronto e verificado

- Aplicativo Avalonia para Windows x64 com Início, Importações e Preferências, em tema claro e escuro.
- Importações com Resumo, Compras e Registros; filtros por período, base, produto, origem, UF, URF e município; busca, ordenação e paginação.
- Base SQLite versionada, com revisões integrais, troca atômica, retomada após falha e cópias conferidas.
- Consulta sem rede e com a mesma revisão após fechar e reabrir.
- Regras de cálculo iguais às do Python em 67 consultas comparadas valor a valor.
- Perfil de demonstração com fonte simulada e quatro resultados de atualização: sucesso, queda, HTTP 429 e publicação alterada no meio.

Os testes, as medições e o roteiro no Windows estão em [EVIDENCIAS.md](EVIDENCIAS.md).

## O que não existe ainda

- **Dados reais.** O adaptador do Comex Stat só foi testado com respostas simuladas e não está ligado ao aplicativo. O perfil de trabalho abre vazio.
- Exportação para Excel e PDF, restauração de cópia pela interface e importação do histórico do Python.
- Instalador, assinatura e atualização automática.
- Estoque, Crédito e assistente de IA. Este último tem só a [proposta de arquitetura](adr/0010-assistente-ia.md).
- Usuários e permissões.

## Pendências de validação

| Item | O que falta |
| --- | --- |
| Diferenças de regra | Aprovar as dez listadas em [PARIDADE.md](PARIDADE.md#diferenças-que-aguardam-validação) |
| Comex Stat real | Homologar com autorização e poucas requisições |
| Escala de 125% e 150% | Tamanhos equivalentes testados sem monitor; falta ver em tela com essa escala |
| Leitor de tela | Nomes e papéis conferidos por UI Automation; falta uso real com Narrador ou NVDA |
| Atalhos de teclado | Conferidos em teste sem monitor; falta repetir com teclado na janela real |
| Outros computadores | Só esta máquina foi usada; Windows 10 não foi testado |
| Falta de energia | A queda do processo foi ensaiada; corte de energia não |
| CI | O workflow foi escrito e seus comandos rodaram localmente; ainda não rodou no GitHub |
| Fonte Manrope | Autorizar o download e a inclusão do arquivo, ou manter Inter |
