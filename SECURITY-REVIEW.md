
## Problemas de segurança encontrados

1. **Alta — Autorização de contas e papéis:** as rotas de gestão de usuários e papéis não exigiam autorização, permitindo operações administrativas, como atribuir o papel `Admin`.
2. **Alta — Cadastro e primeiro administrador:** o cadastro público podia atribuir privilégios de administrador ao primeiro usuário, acoplando a criação de uma conta privilegiada a uma rota pública e introduzindo risco de concorrência.
3. **Média — Recuperação de senha:** as respostas podiam revelar se um email estava cadastrado. O fluxo de envio de email não possui implementação.
4. **Alta — EFI/Pix:** uma rota podia devolver o access token da EFI, e endpoints Pix aceitavam esse token enviado pelo cliente.
5. **Alta — Alteração de dados de usuário:** a verificação de propriedade no update do cliente comparava o ID da rota com o ID do usuário carregado por essa mesma rota, sem validar a identidade autenticada.

## Medidas de segurança tomadas

1. **Contas e papéis:** protegi as rotas administrativas com JWT e papel `Admin`; removi tokens dos parâmetros e mantive a autenticação no header `Authorization: Bearer`.
2. **Cadastro e administrador inicial:** o cadastro público cria somente usuários `Cliente`. O bootstrap configurável cria o primeiro usuário como `Admin` quando `InitialAdmin:Email` e `InitialAdmin:Password` estão definidos; a criação foi validada. `InitialAdmin:Name` é opcional.
3. **Recuperação de senha:** as respostas deixaram de diferenciar emails existentes e inexistentes. Como o envio de email não está implementado, o endpoint responde `501 Not Implemented`.
4. **EFI/Pix:** restrigi a rota EFI a administradores autenticados e removi o retorno do token EFI ao cliente. O backend obtém esse token para as chamadas Pix; operações administrativas exigem papel `Admin` e a criação de cobrança exige JWT.
5. **Alteração de dados:** o update do cliente compara o ID solicitado com a claim do usuário autenticado. O update administrativo valida o papel solicitado e impede que o administrador remova o próprio papel por essas operações.

## Validação pendente

Ainda faltam testes funcionais dos fluxos de autorização, das alterações de conta própria e de outra conta, e da integração EFI/Pix em ambiente de desenvolvimento. A recuperação de senha depende da implementação do envio de email.

