# API Ecommerce — Lar Doce Ar

API do ecommerce Lar Doce Ar, construída com ASP.NET Core 8, Entity Framework Core, Identity e MySQL.

Este guia descreve como preparar e executar a API localmente. A execução com Docker ainda precisa ser corrigida e validada; veja [Docker](#docker).

## Pré-requisitos

- .NET 8 SDK.
- MySQL 8.x em execução local, acessível pela API.
- Acesso ao repositório.
- (Para aplicar migrations) ferramenta `dotnet-ef` 8.x. Se o comando `dotnet ef` não estiver disponível, instale-a com:

  ```powershell
  dotnet tool install --global dotnet-ef --version 8.0.0
  ```

## 1. Obter o código e restaurar dependências

```powershell
git clone https://github.com/JulioCSSousa/back-ecommerce.git
cd back-ecommerce
dotnet restore
```

Se você já clonou o repositório, entre na pasta do projeto e execute `git pull` na branch desejada antes de continuar.

## 2. Preparar o MySQL local

Inicie o serviço MySQL e crie um banco para desenvolvimento, por exemplo `ecommerce_dev`. Use uma conta MySQL com permissão para criar e alterar tabelas nesse banco. Não use credenciais de produção.

No PowerShell, defina o ambiente como `Development` antes de configurar e executar a aplicação. Mantenha os passos seguintes no mesmo terminal; se abrir outro, repita este comando:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
```

A aplicação seleciona `ConnectionStrings:LocalConnection` quando o ambiente é `Development`. Configure essa conexão com os dados do seu MySQL usando **User Secrets**, em vez de colocar senhas no README ou versioná-las em `appsettings.json`:

```powershell
dotnet user-secrets set "ConnectionStrings:LocalConnection" "Server=localhost;Port=3306;Database=ecommerce_dev;User ID=<USUARIO_MYSQL>;Password=<SENHA_MYSQL>;"
```

Substitua os valores entre `<...>` pelos dados da sua instalação. A connection string precisa apontar para o banco local que você acabou de criar. User Secrets sobrescrevem valores locais de `appsettings.json`; um clone limpo precisa receber sua própria configuração por este passo a passo.

## 3. Configurar JWT e administrador inicial

Configure uma chave JWT própria para desenvolvimento e as credenciais do administrador inicial:

```powershell
dotnet user-secrets set "Jwt:JWT_KEY" "<CHAVE_JWT_FORTE_E_ALEATORIA>"
dotnet user-secrets set "InitialAdmin:Email" "admin@localhost.test"
dotnet user-secrets set "InitialAdmin:Password" "<SENHA_FORTE_DO_ADMIN>"
dotnet user-secrets set "InitialAdmin:Name" "Administrador local"
```

`InitialAdmin:Name` é opcional. Email e senha do administrador devem ser configurados juntos: se ambos estiverem ausentes, o bootstrap não cria a conta; se somente um estiver definido, a aplicação falha ao iniciar. Com os dois definidos, a API cria o usuário se ele ainda não existir e garante que tenha o papel `Admin`. A API não define uma senha padrão no código; escolha uma senha própria e forte.

O projeto já tem um `UserSecretsId`; portanto, não é necessário executar `dotnet user-secrets init`. User Secrets são locais e não são incluídos no clone nem enviados ao repositório.

## 4. Criar/atualizar o esquema do banco

A API **não aplica migrations automaticamente**. Com o MySQL iniciado e a connection string configurada, execute na raiz do projeto e no mesmo terminal em que definiu `ASPNETCORE_ENVIRONMENT` como `Development`:

```powershell
dotnet ef database update --project EcommerceApi.csproj --startup-project EcommerceApi.csproj
```

Faça isso antes da primeira execução: a inicialização cria os papéis do Identity e, quando configurado, o administrador inicial, então as tabelas já precisam existir.

## 5. Executar a API

No mesmo terminal com `ASPNETCORE_ENVIRONMENT=Development`:

```powershell
dotnet run --no-launch-profile
```

O endereço configurado atualmente é `http://localhost:5000`. Abra o Swagger em:

- <http://localhost:5000/swagger>

O Swagger permite consultar os endpoints e testar as chamadas. Para endpoints protegidos, faça login em `POST /api/accounts/login`, copie o JWT retornado e use **Authorize** no Swagger com o token Bearer.

## 6. Primeiro acesso e permissões

Com `InitialAdmin` configurado, entre usando o email e a senha definidos no passo 3. O bootstrap é executado ao iniciar a aplicação, após as migrations terem sido aplicadas. Se o usuário já existir, a API não cria outro; garante que ele pertença ao papel `Admin`.

O cadastro público `POST /api/accounts/register` cria uma conta com papel `Cliente`, não uma conta administrativa. Para acesso administrativo local, use o usuário inicial configurado no passo 3.

## Configuração por ambiente

- `Development`: usa `ConnectionStrings:LocalConnection`.
- `Production`: usa `ConnectionStrings:AivenConnection`.
- Outros nomes de ambiente não têm uma conexão configurada no código e impedem a inicialização.

Para desenvolvimento, mantenha `ASPNETCORE_ENVIRONMENT=Development` e configure a connection string local nos User Secrets. Não coloque senhas, chaves JWT ou credenciais de administrador em commits. User Secrets são apenas para desenvolvimento local; em produção, use um gerenciador de segredos apropriado.

## Docker

O repositório contém `Dockerfile` e `compose.yaml`, mas o fluxo Docker e a criação do container MySQL ainda não foram validados. O mapeamento de portas e as variáveis de ambiente do Compose precisam ser alinhados com a porta e a connection string esperadas pela aplicação antes de usar esses arquivos como procedimento de instalação. Até essa validação, siga os passos locais acima.

## Integração EFI Bank

A configuração de credenciais e certificados EFI Bank não está incluída neste guia. As rotas que dependem dessa integração podem exigir configuração adicional e não estarão prontas apenas seguindo os passos de execução local acima.