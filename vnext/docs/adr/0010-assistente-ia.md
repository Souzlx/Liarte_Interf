# 10. Assistente de IA transversal e somente leitura

**Estado:** primeira parte implementada, sobre Importações. O modelo de linguagem local acompanha o instalador desde a versão 6.0.0-beta.13, com aprovação do responsável em 27/12/2026.

## O que existe hoje

A tela Assistente responde perguntas em português com os dados públicos do Comex Stat que já estão no computador. Quem entende a frase são regras em C# (`QuestionReader`), não um modelo. Isso funciona sem internet, sem custo e sem enviar nada para fora.

- A frase vira um `ImportQuestion`, com campos fechados: o que calcular, medida, filtros, período, referência e quantidade de linhas. `ImportOperations` consulta e calcula. Um modelo, quando houver, preencherá o mesmo pedido, e as contas não mudam.
- Uma palavra que não foi entendida interrompe a resposta. Ignorá-la responderia a outra pergunta.
- "Sem a China", "da Europa" e "para o Nordeste" viram a lista exata de países ou UFs que entram na conta, a partir dos nomes da base. O recorte mostra o que foi dito, não a lista.
- Os nomes de países, UFs, portos e municípios vêm da base e mudam com ela. O código guarda só o que a base não diz: outros nomes do mesmo país (`CountryNames`) e a que região cada um pertence (`Regions`).
- Cada resposta usa uma única revisão, mostra o recorte que considerou e abre o mesmo recorte em Importações.
- As perguntas não são gravadas em disco nem nos registros técnicos, exceto as que o usuário marca como certas ou corrige. O jeito de falar é guardado como contagem, sem o texto.
- Identidade e permissões não foram necessárias, porque os dados são públicos. Estoque e Crédito continuam fora até existirem.

### Escrita de mensagem e erros

Antes das outras regras, `Shorthand` troca abreviações e expressões pelas palavras por extenso, e `Spelling` compara o que sobrou.

- Uma palavra só é corrigida quando existe uma única possível: uma letra trocada, a mais ou a menos, ou o mesmo som ("asetona", "xina"). O som vale apenas para nomes da base e termos do assunto, porque aproxima demais as palavras comuns.
- `Chemicals` lista produtos que existem e não são acompanhados. "Ciclohexanol" está a uma letra de "ciclohexano", mas é outro produto: não é corrigido, e a Lia pergunta de volta.
- Longe demais para corrigir, o nome mais parecido vira "Você quis dizer …?", sem usar o modelo.
- Perguntas sobre a própria base, como "o que é CIF?" e "até quando vão os dados?", têm resposta escrita em `QuestionReader.Facts` e só valem quando a frase inteira é isso.

O vocabulário veio de listas públicas de abreviações e de erros de ortografia, sem coletar mensagens de ninguém.

### Aprendizado com o uso

O assistente não treina um modelo: guarda o que o usuário ensina e aplica nas perguntas seguintes.

- "Ensinar" dá significado a uma palavra não reconhecida: "solventes" quer dizer "acetona e MEK".
- "Não era isso" associa a pergunta inteira a outra forma de dizê-la. "Acertou" põe a pergunta entre as sugestões.
- Uma lição só troca palavras por outras que as regras já entendem. O significado é lido antes de guardar e recusado se não for compreendido. Assim, uma lição pode levar a outro recorte, mas nunca a uma conta errada.
- A resposta mostra a lição que usou, e "Aprendido" lista e esquece cada uma.
- Fica em `assistente-aprendizado.json`, na pasta de dados do perfil, só neste computador. Uma continuação, como "e da Índia?", não é guardada, porque depende da conversa.

O aprendizado é pessoal nesta fase. Quando o LIARTE tiver um servidor com base única, decide-se se as lições passam a ser compartilhadas; `ILessonStore` é o ponto de troca.

### Conversa, personalidade e limites

`SmallTalk` lê cumprimentos, agradecimentos, despedidas e perguntas sobre a própria Lia. São listas fechadas de frases, sem rede. Um erro de digitação em uma palavra ou uma figurinha não impedem a leitura.

- Só vale quando a mensagem inteira é conversa. "Bom dia, quanto importamos da China?" é uma pergunta: o cumprimento volta acima da resposta, e o número é o mesmo de sem ele.
- As frases estão escritas em `SmallTalk.Replies.cs`, em três tons: neutro, informal e formal. Alternam a cada resposta, não citam números da base e não fingem que a Lia é uma pessoa.
- O tom vem das palavras da mensagem. Sem sinal nela, vale o de costume, que só é conhecido depois de três sinais e muda se a pessoa mudar. A leitura das perguntas e as contas nunca dependem do tom.
- `Manner` guarda o nome, se a pessoa disser, duas contagens de tom, o dia do último cumprimento e quantas respostas já foram dadas. Não guarda o que foi escrito nem ofensas. Fica no arquivo das lições e pode ser apagado em "Aprendido" ou com "esqueça meu nome".
- `Courtesy` reconhece palavrões e ofensas. A Lia pede respeito sem devolver, não os repete, não os aprende e não os aceita como nome. Uma pergunta com palavrão é respondida sem ele e não entra nas sugestões. A lista só tem palavras sem outro sentido no comércio.
- Convites e provocações pessoais recebem uma mudança de assunto. Quem diz que pensa em morrer recebe o telefone do CVV, 188, em vez de "não reconheci". Essa leitura é uma regra (`Danger`) e não depende do modelo, que só a complementa.

### Dúvidas de uso

`UsageHelp` explica o aplicativo com textos prontos, escritos em `UsageHelp.Answers.cs`. Nenhum texto é gerado.

- Cada assunto é reconhecido por ideias, e não por frases: "exportar" e "excel" juntas levam à exportação, escritas de qualquer jeito.
- Um número pedido vem antes. A explicação só passa à frente quando a frase é claramente uma dúvida, como "como exporto?".
- Quando a frase fala do aplicativo e nenhum assunto serve, a Lia diz que ainda não sabe explicar.
- Os testes conferem que cada botão citado existe nas telas, que cada exemplo citado funciona e que todo assunto é alcançado por alguma frase de `duvidas-simuladas.txt`.

### Palavras comuns

`CommonWords` guarda as palavras do português que podem ser deixadas de lado e as que são conhecidas, mas mudam o pedido. As primeiras saem da frase antes da leitura, a menos que façam parte de um nome da base. As outras são citadas na resposta quando não há como atendê-las. Um teste insere palavras comuns em milhares de perguntas e confere que o pedido lido continua o mesmo.

### Termos, associações e outros assuntos

Nenhuma palavra comum pode deixar a pessoa sem resposta nem pedir para ser ensinada. `OrdinaryWords` guarda mais de 15 mil formas do português do dia a dia, e quatro fontes de texto pronto respondem o que não é uma consulta:

- `TradeTerms` define mais de 140 termos de quem importa, como Duimp, drawback, CFR e demurrage. Os textos foram comparados com páginas do governo e de empresas do setor e não citam alíquotas nem prazos.
- `ProductFacts` diz em uma frase o que é cada produto acompanhado. Vem de conhecimento geral de química, sem conferência por um especialista.
- `Associations` liga uma palavra ao que a base tem de mais próximo. "Lucro" explica que a base não tem a venda e sugere o preço por mês, já com o produto citado na pergunta.
- `SmallTalk` responde a uma frase inteira sobre outro assunto. Distingue notícia triste, dor, boa notícia, comentário e pergunta de conhecimento geral, que a Lia diz não saber.

Uma palavra que não muda as importações nunca é retirada em silêncio. "Acetona azul" diz que não sabe responder com "azul" e oferece a pergunta sem ela, que só é respondida depois do clique.

### Comandos

O Assistente também abre telas, muda o tema e limpa a conversa. `CommandReader` lê o pedido antes da pergunta e devolve um item de uma lista fechada (`AssistantCommand`); quem executa é a janela.

- Só vale quando todas as palavras são conhecidas. "Não mude para o modo escuro" não muda nada.
- "Abra as importações da China em 2025" responde e abre o mesmo recorte em Importações. Se o recorte não for entendido, nada é aberto.
- Atualizar a base e exportar continuam nas telas próprias; o Assistente diz onde. Nenhum comando altera dados.
- O tema é a única preferência que um comando muda, porque aparece na hora e se desfaz do mesmo jeito.

### Modelo local

Quando as regras não entendem uma frase, um modelo pequeno pode reconhecer que tipo de pergunta ela é. Roda no processador do próprio computador, sem rede e sem custo por uso.

- `IIntentModel` é o contrato: recebe a frase e devolve um item de uma lista fechada (`Intent`), ou nada. `LocalIntentModel`, em `LIARTE.Modules.Assistant.Model`, usa a biblioteca LLamaSharp (licença MIT) e o arquivo `modelo/lia.gguf`, ao lado do programa. Sem o arquivo, a Lia funciona só com as regras.
- O modelo não vê a base, não escreve texto e não calcula. `QuestionReader.Rewrite` monta a frase com os nomes e o período que as regras reconheceram e confere se ela é entendida com os mesmos filtros.
- Não há sugestão quando algo ficaria de fora: uma exclusão, dois períodos ou uma palavra que pode ser um nome, como em "preço do zorbital".
- A frase vira a pergunta "Você quis dizer …?". Só é respondida depois do clique, pelas mesmas regras e contas. O clique guarda a lição, então a mesma frase é respondida direto da próxima vez.
- Não é chamado para o que as regras já respondem ou recusam com motivo, nem para mensagens com palavrão. A Lia espera até 20 segundos, e dá para cancelar.
- As instruções são processadas uma vez por computador e guardadas em `modelo/preparado.bin`, na pasta de dados do perfil, com verificação de integridade. A memória é devolvida depois de dez minutos sem uso.
- Um erro dentro da biblioteca fecha o programa, e o C# não consegue evitar. Por isso só é usada a leitura do texto, sem gramática nem geração. Se o programa fechar três vezes com o modelo trabalhando, ele fica desligado até a próxima versão.

**Tipo da conversa.** O mesmo modelo também indica o tipo de uma conversa que as regras não conhecem, como "tô um caco hoje" (`SenseAsync`, com as instruções de `TalkPrompt`).

- Escolhe um rótulo de uma lista fechada: cumprimento, cansaço, notícia triste, pedido que a Lia não faz e outros. A resposta é um texto pronto de `SmallTalk.Replies.cs`; o modelo continua sem escrever nada.
- Só é chamado quando a frase não fala de importações e nenhuma regra respondeu. Das 1.915 frases dos testes que não esperam um número, 33 chegavam a ele em 30/12/2026, nenhuma delas uma pergunta sobre a base.
- Com menos de 80 % de certeza, ele não opina, e a Lia diz com o que pode ajudar. Para risco à vida, bastam 50 %.
- Espera até 6 segundos. Na primeira vez em cada computador, o preparo passa disso, e a frase recebe a resposta das regras; as seguintes já têm o modelo. Uma frase que não fala de importações nem pergunta nada não passa pela sugestão de perguntas, que teria o seu próprio preparo: na prova em tela de 30/12/2026, os dois juntos levavam 21 segundos. As instruções ficam em `modelo/conversa.bin`, com cerca de 37 MB.

**Medição de 30/12/2026,** com `falas-simuladas.txt` e o mesmo computador: nas 30 frases da segunda prova, escritas depois de prontos os exemplos, 20 certas, nenhuma trocada e 10 sem palpite. Nas 60 da primeira, 30 certas, 4 trocadas e 26 sem palpite; parte dos exemplos foi escrita depois de vê-la. Mediana de 0,17 segundo por frase. Com as duas escolhas abertas, o LIARTE ocupou 2 GB.

**Modelo escolhido:** Qwen3.5-2B, comprimido em 4 bits (1,28 GB, licença Apache 2.0), descrito em `tools/modelo.json`. Cada arquivo de uma publicação no GitHub precisa ter menos de 2 GiB, o que exclui modelos maiores dentro do instalador.

**Primeira tentativa, abandonada:** pedir ao modelo a frase inteira. Levava de 4 a 8 segundos e, em 13 perguntas válidas, só quatro frases serviram, todas parecidas com os exemplos.

**Medição de 27/12/2026,** com `frases-simuladas.txt` e um Ryzen 7 5700X, sem placa de vídeo: de 106 frases, 82 certas, 5 trocadas e 19 sem sugestão; 0,4 segundo por frase. Nas 46 da prova, escritas depois do ajuste e por isso mais próximas do uso, 33 certas, 4 trocadas e 9 sem sugestão. Uma das trocas, sobre transportadora, passou depois a ser recusada pelas regras. A primeira preparação levou 15 segundos, e abrir de novo, 2,5. Limitado a dois núcleos, a preparação levou 31 segundos e cada frase, 0,7: ali, a primeira pergunta fica sem sugestão, e as seguintes já têm. Depois de ampliar o vocabulário, na beta 13 e de novo na beta 14, as mesmas 106 frases deram 83 certas, 4 trocadas e 19 sem sugestão. Falta medir em um computador mais simples de verdade. O LIARTE passou de 231 MB para 1,8 GB de memória com o modelo aberto.

**No instalador:** com o modelo, o `Setup.exe` passa de 72 MB para 1,34 GB. A primeira atualização de quem já usa a versão sem modelo tem esse tamanho; entre duas versões com o mesmo modelo, 0,15 MB. O Velopack guarda o pacote completo, então o LIARTE deve ocupar cerca de 2,8 GB em disco (soma das partes, ainda não medida em uma instalação).

A biblioteca está na versão 0.30.0 porque a 1.1.2 exige pacotes do .NET 11, e o LIARTE usa o .NET 10. `SuggestionTests` cobre o contrato com um modelo simulado e, com `LIARTE_MODELO` apontando para o arquivo, repete a medição.

### Limites conhecidos

- As regras cobrem as formas comuns de perguntar. Frases fora delas recebem "Não reconheci".
- Não explicam causas e não fazem previsões.
- Não comparam um país com um continente nem participações entre períodos. Nesses casos, dizem isso.
- Cruzam duas listas, não três, e só com valores de um período: não há variação, contagem, média ou participação cruzada. A tabela tem até dez linhas e cinco colunas; o restante soma em "Outros". Com meses, são até vinte linhas, e as anteriores somam em "Anteriores".
- Vários números ("valor e peso") saem juntos em um total, em uma lista ou por período. Cruzamento, variação, participação, contagem e média aceitam um por vez. A ordem é a do primeiro número que se soma; por preço, vale a do valor. "O maior em valor e peso" é recusado, porque podem ser dois.
- Variações por mês, trimestre, semestre ou ano comparam sempre com o período logo antes.
- Uma combinação ("sem a acetona da China") sai de todas as contas, menos da participação e da lista de registros. A tela de Importações não tem esse filtro. Na base municipal ela é recusada, porque tiraria o grupo SH4 inteiro.
- "Sem a acetona para São Paulo" é o que foi para São Paulo, sem a acetona. "Sem a acetona de São Paulo" tira só a acetona de lá. O recorte mostra qual das duas foi entendida.
- "Fornecedor" é respondido por país, com aviso, porque a fonte não identifica empresas. Perguntas sobre vendas são recusadas.
- Cidades com o mesmo nome em estados diferentes entram juntas, e o recorte mostra as duas. Dizer a UF separa.

## Contexto

O LIARTE deve permitir perguntas em português sobre Importações e, quando existirem, Estoque e Crédito. Um modelo de linguagem interpreta bem uma pergunta, mas pode errar contas e afirmar o que não sabe. Os números do LIARTE são exatos e rastreáveis, e isso não pode se perder na resposta.

## Decisão

O modelo interpreta a pergunta, pede operações de uma lista fechada e explica o resultado. Quem consulta e calcula são os serviços em C#.

```mermaid
flowchart LR
    P[Pergunta] --> A[Assistente]
    A <--> M[Modelo local ou externo]
    A --> V[Autorização e validação]
    V --> I[Importações]
    V --> E[Estoque]
    V --> C[Crédito]
    I --> R[Resultado e proveniência]
    E --> R
    C --> R
    R --> A
    A --> T[Resposta com números inseridos pelo C#]
```

### Limites entre módulos

- O assistente será um módulo próprio. Ele conhecerá os contratos de `Application` de cada módulo e nenhuma tela, SQL ou cliente HTTP.
- Os módulos não conhecerão o assistente nem uns aos outros. Uma pergunta que cruza módulos vira uma operação em cada um, e o assistente apresenta os resultados lado a lado.
- A composição continua em `AppHost`. Sem o assistente registrado, o aplicativo funciona igual.

### Operações permitidas

- Cada operação tem nome, parâmetros tipados, limites e resultado definidos em C#. O modelo só preenche parâmetros.
- Os parâmetros passam pela mesma validação da interface. Um NCM inexistente ou um período sem cobertura é recusado do mesmo jeito.
- Não há operação que receba SQL, caminho de arquivo, endereço ou código.
- Todas são de leitura. Atualizar a base, restaurar cópias e mudar preferências, exceto o tema, ficam fora da lista, assim como qualquer escrita em ERP, Comex Stat, Tiino ou bases corporativas.
- Há limite de operações por pergunta, de linhas por resultado e de tempo. O usuário pode cancelar.

### Números e proveniência

- O modelo indica qual campo do resultado quer mostrar; o texto do número é escrito pelo C#, com o mesmo formato das telas.
- Um número escrito pelo próprio modelo que não corresponda a um campo devolvido invalida a resposta. Nesse caso, aparece só o resultado da consulta.
- Toda resposta traz base, filtros, período, revisão, publicação da fonte e data da conferência. Um comando abre a mesma consulta no módulo.
- As operações de uma resposta usam a mesma revisão de cada módulo.
- Período sem cobertura, peso ausente e resultado vazio são situações diferentes e são ditas como tal. Dado ausente nunca é tratado como zero nem estimado.
- Dados sintéticos continuam identificados.

### Autorização

- A permissão combina usuário, módulo e operação, e é negada por padrão.
- A verificação ocorre no C#, antes de cada operação. Instruções ao modelo não são controle de acesso.
- O modelo recebe apenas a lista de operações que o usuário pode usar.
- Hoje o LIARTE VNext não tem usuários: `ModuleRegistry` informa se um módulo está disponível, não quem pode usá-lo. A identidade precisa vir de um provedor corporativo, a definir. Um login fictício não serve.

### Dados enviados ao modelo

| Classe | Exemplo | Modelo local | Modelo externo |
| --- | --- | --- | --- |
| Pública | Totais do Comex Stat | Permitido | Exige habilitação pelo responsável |
| Interna | Estoque, consumo, custos | Conforme permissão | Bloqueado sem política e autorização específicas |
| Restrita | Dados pessoais, financeiros, crédito | Conforme permissão | Bloqueado sem política e autorização específicas |

- Cada operação declara a classe do seu resultado. A saída para um modelo externo é decidida por essa classe, no C#.
- A pergunta digitada também pode conter dado restrito. Por isso, um modelo externo só fica disponível se a política cobrir o texto livre.
- O registro guarda usuário, operação, parâmetros não sensíveis, revisão e resultado da autorização. Perguntas e respostas não são gravadas por padrão.

### Texto que vem dos dados

Descrições, nomes e observações são dados, nunca instruções. Uma frase maliciosa em um cadastro pode enganar o modelo; como só existem operações de leitura autorizadas, ela não consegue alterar nada nem ampliar o acesso.

### Fornecedor e funcionamento offline

- Um único contrato interno separará o assistente do modelo. Serão possíveis modelo local, API externa ou os dois, com escolha por classe de dado.
- O contrato será definido junto com a primeira integração real. Antes disso, seria um palpite.
- Sem modelo ou sem internet, o assistente informa que está indisponível. Consultas, filtros e exportações não dependem dele.

## O que já existe e será reaproveitado

| Necessidade | No código atual |
| --- | --- |
| Consulta independente da interface | `IImportReader` |
| Parâmetros tipados e validados | `Selection` |
| Números exatos e já calculados | `MarketAnalysis`, `ExactRatio` |
| Filtros e proveniência com o resultado | `ImportQueryResult` traz `Selection` e `RevisionInfo` |
| Mesma revisão em várias consultas | Parâmetro `revisionId` de `QueryAsync` |
| Ausência de cobertura explícita | `CoverageUnavailableException` |
| Identificação de dados sintéticos | `RevisionInfo.IsSimulated` |

A primeira parte usa todos eles e acrescentou só o módulo `Modules.Assistant` e a sua tela, sem dependência nova.

## Alternativas recusadas

- **Modelo gerando SQL:** contorna as regras de cobertura, de bases separadas e de autorização.
- **Enviar as linhas para o modelo calcular:** perde exatidão e expõe mais dados que o necessário.
- **Um assistente por módulo:** repete autorização e proveniência e impede perguntas que cruzam áreas.
- **Servidor separado:** acrescenta operação e rede sem necessidade para um aplicativo local. Reconsiderar se a autorização corporativa exigir.

## Condições para ligar um modelo ou incluir dados internos

1. Importações homologada com a fonte real. Atendida.
2. Provedor de identidade e permissões definidos.
3. Política de dados aprovada, por classe e por tipo de modelo.
4. Conjunto de perguntas com respostas esperadas, incluindo ausência de dado, pedido proibido e tentativa de instrução escondida nos dados. Iniciado em `LIARTE.Modules.Assistant.Tests`.
5. Aprovação do responsável pelo projeto.

## Como será aceito

- Todo número da resposta coincide com o da consulta aberta no módulo.
- Pedido não autorizado é recusado antes de ler dados.
- Nenhuma operação de escrita é alcançável, conferido por teste de arquitetura.
- Com o modelo desligado, as suítes atuais passam sem mudança.
