# Decisões de arquitetura

Cada decisão traz o motivo e o que faria reconsiderá-la.

## 1. Solução isolada em `vnext/`

O aplicativo em Python segue em uso e não pode ser afetado. A solução nova tem documentação, dependências e CI próprios. Reconsiderar quando o VNext substituir o Python.

## 2. Avalonia 12 com MVVM e bindings compilados

Avalonia permite reproduzir o desenho aprovado no Figma, tem suporte a Windows, macOS e Linux e testes sem monitor. Bindings compilados transformam erros de tela em erros de compilação. CommunityToolkit.Mvvm evita código repetitivo.

## 3. SQLite sem ORM

As consultas são poucas, conhecidas e sensíveis a desempenho. SQL explícito com parâmetros permite controlar transações, interrupção e plano de execução. Um ORM acrescentaria uma camada sem benefício aqui.

## 4. Revisão integral com ativação atômica

O Comex Stat corrige meses antigos e pode excluir registros. Acrescentar linhas à base existente deixaria restos. Cada atualização monta uma revisão completa e a ativa de uma vez. O custo é espaço para duas revisões: cerca de 36 MB por milhão de registros em cada uma.

## 5. Inteiros exatos e 64 bits por registro

Ponto flutuante produziria totais diferentes conforme a ordem da soma. O Python aceita métricas de até 256 dígitos por linha; o VNext recusa um registro acima de 9,2 quintilhões de centavos. Nenhum registro de comércio exterior chega perto disso, e a recusa é explícita.

## 6. Soma no C#, não no `GROUP BY`

A primeira versão agrupava por mês, país e produto no SQLite. O plano mostrava uma árvore temporária ordenando todas as linhas para gerar quase tantos grupos quanto linhas. Ler em sequência e somar em 128 bits reduziu a consulta de 90 mil registros de 304 ms para 65 ms. Reconsiderar se surgirem agregações que caibam em um índice.

## 7. Um único ponto de acesso à rede

O adaptador do Comex Stat foi homologado em 26/12/2026 e só o `AppHost` o escolhe, no perfil de trabalho. Testes recebem sempre um transporte simulado, e um teste de arquitetura confere as duas regras. A carga integral lê mais de 500 MB; por isso só se repete quando há publicação nova ou uma vez por semana.

## 8. Conferência na publicação, não em cada consulta

O Python revalida as linhas ao carregar o período. O VNext confere todas as linhas ao publicar, ao auditar e ao copiar ou restaurar. Uma alteração manual do arquivo entre esses momentos não é percebida pela consulta. Reconsiderar se o arquivo puder ser alterado por outros programas.

## 9. Fonte Inter no lugar de Manrope

O Figma usa Manrope. O pacote oficial do Avalonia já traz Inter, com licença OFL e algarismos alinhados. Incluir Manrope exige baixar e versionar o arquivo da fonte, o que aguarda aprovação.

## 10. Assistente de IA transversal e somente leitura

Proposta para uma fase posterior, sem código nesta etapa. O modelo interpreta e explica; os serviços em C# consultam e calculam. Veja [o documento completo](0010-assistente-ia.md).

## 11. Gravador próprio de Excel

O arquivo precisa de poucas abas, formatos fixos e valores decimais exatos. Fazer isso aqui evita mais uma dependência e mantém o controle sobre cada número. O gravador escreve o Open XML em sequência, sem carregar a pasta inteira na memória, e recusa valores que o Excel arredondaria. Reconsiderar se surgirem gráficos, fórmulas ou tabelas dinâmicas.

## 12. PDF com SkiaSharp

O Skia já acompanha o Avalonia, com licença MIT, então o PDF não acrescenta componente ao pacote. As fontes e a marca são as do aplicativo e o resultado não depende do computador. O desenho usa ponto flutuante só para posições; os textos chegam prontos.

## 13. Interface sem textos de apoio

Diretriz do responsável em 26/12/2026: ficam números, ações e avisos que mudam uma decisão. Explicações ocasionais vão para a dica. A marca DEMO e as mensagens de erro continuam sempre visíveis.

## 14. Velopack para instalar e atualizar

O Inno Setup, usado na versão em Python, instala mas não atualiza. O Velopack faz os dois, tem licença MIT, não traz outras dependências e também gera pacotes para macOS e Linux, previstos na Fase 06. Instala por usuário, sem administrador.

O aplicativo consulta as dez publicações mais recentes do repositório e ignora as da versão em Python. Se dez publicações do Python saírem depois da última do LIARTE 6, a atualização deixa de ser encontrada até a próxima. Reconsiderar se a empresa exigir instalação para todos os usuários ou distribuição por servidor interno.

Com o repositório privado, as publicações exigem uma credencial, que não pode ir dentro do aplicativo. O Velopack aceita outras origens, como uma pasta de rede ou um repositório só de instaladores. A escolha é do responsável e troca uma linha em `AppUpdates.cs`.

## 15. Média do gráfico como parte das colunas

A linha tracejada em segmentos parecia quebrada e sobreposta. Agora é uma curva tracejada, fina e translúcida, na cor das colunas e atrás delas, porque as colunas são a informação principal. A área entre a curva e o zero recebe uma sombra suave. Com colunas muito finas, elas clareiam e a linha transparece.

A curva passa pelos valores exatos de cada mês e não os ultrapassa entre eles, o que uma suavização comum faria.

## 16. Estoque sobre uma base em memória

A base de Estoque é uma fotografia: cabe na memória, é trocada inteira e não tem histórico próprio. Um banco local acrescentaria migrações e cópias sem ganho; analisar 12 meses leva cerca de 0,1 s. Reconsiderar se a fonte passar a ser ERP ou SQL, com atualização por partes.

## 17. PBIX fora desta entrega

O modelo do Power BI usa um formato próprio, que o VNext ainda não lê. O Python lê com a biblioteca `pbixray` e gera a base `.liarte`, que o VNext abre. A forma definitiva de obter os dados depende da fonte que o responsável confirmar.
