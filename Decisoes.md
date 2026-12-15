# Decisões do projeto

Este arquivo registra decisões de implementação e o motivo delas. O estado de cada item é indicado para diferenciar o que já foi escolhido e validado do que ainda precisa de correção ou confirmação.

## Contas, autenticação e autorização

- **Inicialmente Retornei a branch origin do projeto para refletir o estado anterior a este teste. Havia mudanças para não mais usar login de clientes, apenas um admin responsável por alterar os produtos sendo estes produtos afiliados ou pedido por whatsapp, sem carrinho ou geração de pedidos
- **Usar JWT para autenticar chamadas protegidas.** As roles são emitidas e verificadas usando a claim `role`. O usuário não deve enviar seu próprio ID em operações que podem obter sua identidade a partir do token.
- **Permitir que um cliente altere apenas a própria conta.** O servidor compara o ID alvo com a identidade autenticada. Operações de gestão de usuários e alteração de roles ficam restritas a `Admin`.
- **Criar o primeiro administrador por configuração, não pelo cadastro público.** No início da aplicação, `InitialAdmin:Email` e `InitialAdmin:Password` criam o administrador quando ainda não existe; `InitialAdmin:Name` é opcional. Email e senha devem ser configurados juntos. Validei manualmente a criação do primeiro usuário como `Admin`.
- **Recuperação de senha permanece indisponível até existir envio de email.** O endpoint responde `501 Not Implemented` em vez de afirmar que enviou instruções.

## Persistência e pedidos

- **Manter a separação por serviço, repositórios e Unit of Work.** O serviço concentra as regras do pedido; os repositórios acessam os dados; a Unit of Work coordena gravação e transação.
- **O servidor é a fonte de verdade para valores do pedido.** O cliente envia produtos e quantidades, mas a API consulta os produtos no banco e calcula preço unitário, subtotal e total. Os valores enviados pela interface não devem ser usados como preço confiável.
- **Gravar o pedido, seus itens e a baixa de estoque na mesma transação.** A reserva condicional verifica o estoque disponível no banco. Testei manualmente que não é possível finalizar um pedido sem estoque; a disputa simultânea pela última unidade ainda precisa de um teste concorrente automatizado.
- **Usar uma chave de idempotência por tentativa de finalização, associada ao usuário.** A intenção é que duplo clique ou repetição de rede devolva o pedido já criado, sem criar outro nem baixar estoque novamente. Testei manualmente o duplo clique e não foram criados dois pedidos.
- **Exigir chave de idempotência para finalizar pedido.** O request e a entidade exigem a chave, e a API rejeita chave ausente/vazia. A repetição recupera o pedido existente e tenta devolver a cobrança associada. Ainda faltam testes automatizados para concorrência na criação e para falhas/retries da cobrança.

## Banco e configuração

- **Separar a conexão por ambiente.** `Development` usa `LocalConnection`; `Production` usa `AivenConnection`. Não usar a conexão de produção para testes locais.
- **Aplicar migrations antes do bootstrap.** Fora do Docker, a aplicação não atualiza o esquema por padrão. O Compose de desenvolvimento habilita `Database:ApplyMigrations` e aplica migrations pendentes na inicialização; o bootstrap pressupõe que as tabelas existam.
- **Preservar o histórico da branch principal.** A migration `20261210221028_columnsLenght2`, que havia sido removida da branch de evolução, foi restaurada com seus arquivos originais. Bancos da principal que já a executaram a reconhecem pelo ID; bancos novos ou que ainda não a registraram passam a executá-la.
- **Conciliar os esquemas sem truncar textos antigos.** A migration `PreserveLegacyProductText` mantém `Products.Name` e `Products.Description` em `longtext`, pois a principal já permitia textos maiores que os limites de 100 e 1000 caracteres do modelo. O mapeamento e o snapshot refletem o tipo escolhido. Não se deve presumir que registros legados respeitem esses limites de tamanho.
- **Reconciliar estoque e disponibilidade.** A migration de pedidos adiciona `Stock` com valor inicial zero a produtos antigos, pois a quantidade real não existe no esquema anterior. A migration de conciliação desativa produtos com estoque zero, sem apagá-los; é necessário informar o estoque e reativá-los para que voltem ao catálogo. Essa alteração de disponibilidade é intencional.
- **Validar os dois caminhos sem apagar dados existentes.** Em MySQL 8.4 local, foi criado um banco com as migrations da principal e dois produtos fictícios, inclusive nome e descrição maiores que os limites do modelo; a atualização direta preservou IDs, textos, preços de exemplo e categoria. Também foi criado outro banco vazio com todas as migrations atuais. Foram comparadas colunas e índices entre os dois bancos, sem diferenças. Um terceiro cenário, de banco já criado pela evolução sem a migration restaurada, também foi atualizado. São testes pontuais, não uma garantia para dados arbitrários ou históricos alterados manualmente.
- **Fazer backup antes de atualizar e planejar rollback.** A alteração de valores monetários de `double` para `decimal` pode refletir a representação aproximada dos valores existentes; confira valores críticos. A migration de conciliação não possui reversão automática segura: reduzir novamente os campos de texto pode truncar dados e não restaura os estados anteriores de ativação. Para reverter, restaure um backup verificado. Bancos com migrations parcialmente executadas, colunas criadas manualmente ou histórico divergente exigem diagnóstico específico; não apague migrations nem edite `__EFMigrationsHistory` sem avaliar o esquema.
- **Manter configurações locais fora dos commits.** A API usa `IConfiguration`, com arquivos `appsettings` locais, User Secrets ou variáveis de ambiente. O Compose usa valores públicos exclusivos de demonstração local.
- **Oferecer Docker para desenvolvimento.** MySQL e API foram testados com migrations em banco vazio, login e persistência após recriação dos containers. Não é uma configuração para produção.

## API de produtos e paginação

- **Paginar listas no servidor, mantendo `GetById` como consulta individual.** As listagens de produtos e usuários usam `page` e `len`, com resposta contendo itens e metadados. O formato paginado substitui o array simples, então o consumidor da API precisa ler `itens`.
- **Não usar estoque como filtro implícito na listagem administrativa.** O administrador deve conseguir consultar produtos independentemente do estoque; a disponibilidade é uma informação do produto, não motivo para removê-lo da lista.
- **Desativar automaticamente o produto quando o estoque chega a zero.** A regra vale para criação/alteração de estoque e para reserva da última unidade no pedido, inclusive na atualização condicional feita no banco. Produto sem estoque não pode ser ativado; repor estoque não reativa automaticamente um produto que já foi desativado. Validei manualmente que o produto fica inativo quando o estoque acaba.

## Pagamentos Pix

- **Manter o pagamento atrás de `IPixPaymentService`.** O serviço de pedidos depende da interface, permitindo substituir o provedor externo por um dublê em testes.
- **Usar Pix simulado, sem cobrança real.** O provedor `Simulation` funciona em `Development` e, para demonstração em `Production`, exige a opção explícita `Payment:AllowSimulationInProduction=true`. A confirmação simulada permite ao dono ou administrador marcar o pedido como `Paid`, sem verificar pagamento real, e é idempotente.
- **EfíBank desativada.** Controllers e serviços legados foram preservados para eventual implementação futura; não há provedor real ativo no fluxo de pedidos. Autenticação real, webhook e confirmação de pagamento real não foram validados.

## Segurança e validação

- Os problemas encontrados e as medidas tomadas estão detalhados em `SECURITY-REVIEW.md`.
- A suíte local passou com 50 testes NUnit e xUnit, incluindo regras e integração HTTP com SQLite em memória. O SQLite não verifica diferenças ou migrations específicas do MySQL. Testes concorrentes de reserva e testes do frontend permanecem pendentes.
- A cobertura medida foi 74,25% nas linhas de serviços ativos e entidades; incluindo os serviços legados Efí foi 57,66%. O atendimento da meta depende do escopo aceito na avaliação.
- A busca de avisos de exposição de segredos do GitHub e a revisão do histórico Git não apontaram alertas para o repositório na ocasião em que foram feitas. Isso registra aquela verificação, não garante que nenhum segredo tenha sido exposto antes ou depois.

## Tempo e uso de IA

- **Tempo gasto:** sábado, das 14h às 21h (7 horas); domingo, das 11h às 17h (6 horas); segunda-feira, das 11h às 20h (9 horas); terça-feira, aproximadamente das 10h às 15h12 (5 horas e 12 minutos). Total estimado: 27 horas e 12 minutos.
- **Uso de IA:** GitHub Copilot foi usado intensivamente na análise, implementação, testes, documentação e investigação de configuração. As alterações foram acompanhadas e parte dos fluxos foi validada localmente.
