# Estado atual

As Fases 01 a 04 e o Assistente estão na `main` desde 26/12/2026, e os comandos do Assistente desde 27/12/2026. As versões 6 são publicadas como prévia; a mais recente é a `6.0.0-beta.18`. A versão estável do LIARTE continua sendo a 5.3.1, em Python.

## Pronto e verificado

- Aplicativo Avalonia para Windows x64 com Início, Importações, Estoque, Lia (a assistente) e Preferências, em tema claro e escuro.
- Início com o último mês, os preços que mais mudaram, as maiores origens e os avisos do Estoque.
- Importações com Resumo, Compras, Registros e a página de cada produto; filtros, busca, ordenação, paginação e escolha de colunas.
- Comparação com o mesmo período do ano anterior, concentração das origens e preço por origem, no Resumo.
- Seis métricas no gráfico mensal, com referência de três meses e cópia dos valores.
- Exportação para Excel (período completo ou filtros atuais) e PDF comercial, com andamento e cancelamento. O arquivo sai da mesma revisão que está na tela e é relido antes de substituir o anterior.
- Base SQLite com revisões integrais, troca atômica e retomada após falha.
- Cópias de segurança: criar e restaurar em Preferências, inclusive com a base ilegível. A base substituída é guardada.
- Regras, gráfico e arquivos conferidos contra o Python. Veja [PARIDADE.md](PARIDADE.md).
- Dados reais do Comex Stat, homologados com os 35 NCMs desde 1997. O perfil de trabalho faz a primeira carga sozinho, em cerca de 4 minutos.

- Estoque com Resumo, Posições, Produtos, Comparar e Alertas, a partir de uma base `.liarte` aberta pelo usuário; filtros, busca, limites de alerta ajustáveis e Excel. A data da posição fica sempre visível e vira aviso depois de 31 dias.
- As dez bases de Estoque anteriores ficam guardadas e voltam com um clique.
- Lia, a assistente, que responde perguntas em português sobre Importações, com a base local. Aceita exclusões ("sem a China", "sem a acetona da China"), duas listas cruzadas, variações por período, continentes, blocos e regiões do Brasil, trimestres e semestres. Entende por regras, inclusive abreviações e erros de escrita; o que não reconhece, ela diz e pode ser ensinado. Um modelo de linguagem local, dentro do instalador, sugere o tipo da pergunta quando as regras não bastam. Também abre telas, muda o tema e limpa a conversa. O aprendizado fica no computador. Também conversa em frases simples, acompanha o tom de quem fala e mantém limites de respeito. Também tira dúvidas sobre o uso do aplicativo e oferece a tela citada, explica termos de importação e responde a frases sobre outros assuntos.

Os testes e as medições estão em [EVIDENCIAS.md](EVIDENCIAS.md).

- Instalador do Windows com o .NET incluído, atualização automática e uma janela por perfil. Convive com a versão em Python.

- Consultas salvas em Importações, tamanho da interface de 100 a 150 %, busca de produtos, países e telas, Lia ao lado da tela, atalhos do teclado e tela cheia.

## O que falta para distribuir

- **Certificado de assinatura.** Sem ele, o Windows mostra um aviso ao abrir o instalador. O empacotamento já assina e confere; falta escolher e comprar o certificado. Veja [as opções](CONTRIBUTING.md#assinar).
- **Teste em um computador com Windows 10 e com o antivírus da empresa.** O CI cobre as duas gerações do Windows Server, usuário comum e o Microsoft Defender.

## O que falta no Estoque

- **Fonte definitiva.** O ponto de partida é o BI da empresa, a confirmar pelo responsável; ERP ou SQL são alternativas. Hoje o módulo abre a base `.liarte` que o LIARTE Python gera e não lê `.pbix`.

## O que não existe ainda

- Importação do histórico do Python e o fluxo de Power BI.
- Crédito.
- Perguntas da Lia sobre Estoque. Veja [o que falta](adr/0010-assistente-ia.md#condições-para-ligar-um-modelo-ou-incluir-dados-internos).
- Usuários e permissões.

## Pendências de validação

| Item | O que falta |
| --- | --- |
| Assistente | Usar com perguntas do dia a dia, ensinar as palavras que ele não reconhece e anotar o que não der para ensinar |
| Pausa da fonte (HTTP 429) | Só testada com respostas simuladas; nos 72 pedidos reais, a fonte não pediu pausa |
| Excel | O arquivo passou no esquema oficial Open XML; falta abri-lo no Microsoft Excel, que não há nesta máquina |
| Janela de salvar e abrir arquivo | Usam os diálogos do sistema; falta repetir com uso real |
| Escala de 125% e 150% | Tamanhos equivalentes testados sem monitor; falta ver em tela com essa escala |
| Leitor de tela | Nomes conferidos em teste; falta uso real com Narrador ou NVDA |
| Outros computadores | Só esta máquina foi usada; Windows 10 não foi testado |
| Pasta `substituidas` | Guarda cada base trocada por uma restauração e nunca é limpa sozinha |
| Fonte Manrope | Autorizar a inclusão do arquivo, ou manter Inter |
