# Próximas fases

Cada fase começa com aprovação. As datas dependem das validações indicadas.

| Fase | Entrega | Depende de |
| --- | --- | --- |
| 01 | Fundação e fatia de Importações com dados simulados | Concluída; veja [STATUS.md](STATUS.md) |
| 02 | Importações completa: homologação do Comex Stat, exportação Excel e PDF, cópias pela interface, gráficos restantes | Concluída; veja [STATUS.md](STATUS.md) |
| 03 | Pacote assinado, instalador, atualização e convivência com a versão Python | Instalador e atualização prontos; faltam o certificado e um computador com Windows 10. Veja [STATUS.md](STATUS.md) |
| 04 | Estoque | Concluída com base de teste; falta definir a fonte (BI, ERP ou SQL). Veja [STATUS.md](STATUS.md) |
| 05 | Crédito | Contrato de integração com o Tiino e regras do negócio; o Python não tem este módulo |
| 06 | macOS e Linux | Demanda confirmada |
| Assistente, parte 1 | Perguntas sobre Importações, entendidas por regras locais, com correções do usuário, e comandos para abrir telas e mudar o tema | Concluída; veja [STATUS.md](STATUS.md) |
| Assistente, parte 2 | Modelo de linguagem para frases livres | Escolha do modelo e as condições do [ADR 10](adr/0010-assistente-ia.md#condições-para-ligar-um-modelo-ou-incluir-dados-internos) |

O Assistente recebe Estoque e Crédito quando houver identidade, permissões e regra de uso dos dados.
