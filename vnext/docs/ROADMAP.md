# Próximas fases

Cada fase começa com aprovação. As datas dependem das validações indicadas.

| Fase | Entrega | Depende de |
| --- | --- | --- |
| 01 | Fundação e fatia de Importações com dados simulados | Concluída; veja [STATUS.md](STATUS.md) |
| 02 | Importações completa: homologação do Comex Stat, exportação Excel e PDF, cópias pela interface, gráficos restantes | Validação das [diferenças](PARIDADE.md#diferenças-que-aguardam-validação) e acesso autorizado à API |
| 03 | Pacote assinado, instalador, atualização e convivência com a versão Python | Certificado de assinatura e máquina de teste |
| 04 | Estoque | Regras e amostras aprovadas |
| 05 | Crédito | Contrato de integração com o Tiino |
| 06 | macOS e Linux | Demanda confirmada |
| A definir | Assistente de IA somente leitura, começando por Importações | Condições do [ADR 10](adr/0010-assistente-ia.md#condições-para-começar) |

O assistente não tem posição fixa na fila: pode começar depois da Fase 02 e receber Estoque e Crédito quando esses módulos existirem. Até lá, a única preparação é manter cada módulo consultável por contratos que não dependem da tela.

## Ordem sugerida para a Fase 02

1. Validar as diferenças de regra com quem usa os números.
2. Homologar o adaptador HTTP com um NCM e um ano, em perfil separado e com o limite de requisições atual.
3. Carregar os 35 NCMs e comparar os totais com o Python para o mesmo período.
4. Só então registrar a fonte real no aplicativo.
5. Migrar a exportação Excel, que tem mais regras, e depois o PDF.
6. Expor cópias e restauração em Preferências.
