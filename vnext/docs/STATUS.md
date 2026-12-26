# Estado atual

Fase 02, em 26/12/2026, na branch `feat/vnext-importacoes`. Depende da Fase 01 (`feat/vnext-foundation`). Nada foi mesclado na `main`.

## Pronto e verificado

- Aplicativo Avalonia para Windows x64 com Início, Importações e Preferências, em tema claro e escuro.
- Importações com Resumo, Compras e Registros; filtros, busca, ordenação e paginação.
- Seis métricas no gráfico mensal, com referência de três meses e cópia dos valores.
- Exportação para Excel (período completo ou filtros atuais) e PDF comercial, com andamento e cancelamento. O arquivo sai da mesma revisão que está na tela e é relido antes de substituir o anterior.
- Base SQLite com revisões integrais, troca atômica e retomada após falha.
- Cópias de segurança: criar e restaurar em Preferências, inclusive com a base ilegível. A base substituída é guardada.
- Regras, gráfico e arquivos conferidos contra o Python. Veja [PARIDADE.md](PARIDADE.md).
- Roteiro de homologação do Comex Stat ensaiado sem rede.

Os testes e as medições estão em [EVIDENCIAS.md](EVIDENCIAS.md).

## O que falta para encerrar a Fase 02

A homologação com o Comex Stat real. O adaptador só foi testado com respostas simuladas e não está ligado ao aplicativo; o perfil de trabalho abre vazio. O roteiro está em [CONTRIBUTING.md](CONTRIBUTING.md#homologar-o-comex-stat) e exige autorização do responsável.

## O que não existe ainda

- Instalador, assinatura e atualização automática.
- Importação do histórico do Python e o fluxo de Power BI.
- Estoque, Crédito e assistente de IA. Este último tem só a [proposta de arquitetura](adr/0010-assistente-ia.md).
- Usuários e permissões.

## Pendências de validação

| Item | O que falta |
| --- | --- |
| Diferenças de regra | Aprovar as listadas em [PARIDADE.md](PARIDADE.md#diferenças-que-aguardam-validação) |
| Comex Stat real | Autorizar e executar o roteiro |
| Excel | O arquivo passou no esquema oficial Open XML; falta abri-lo no Microsoft Excel, que não há nesta máquina |
| Janela de salvar e abrir arquivo | Usam os diálogos do sistema; falta repetir com uso real |
| Escala de 125% e 150% | Tamanhos equivalentes testados sem monitor; falta ver em tela com essa escala |
| Leitor de tela | Nomes conferidos em teste; falta uso real com Narrador ou NVDA |
| Outros computadores | Só esta máquina foi usada; Windows 10 não foi testado |
| Pasta `substituidas` | Guarda cada base trocada por uma restauração e nunca é limpa sozinha |
| Fonte Manrope | Autorizar a inclusão do arquivo, ou manter Inter |
