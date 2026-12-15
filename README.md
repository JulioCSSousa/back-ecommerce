# API Ecommerce — Lar Doce Ar

API do ecommerce Lar Doce Ar, construída com ASP.NET Core 8, Entity Framework Core, Identity e MySQL.

## Docker

Instale e inicie o Docker Desktop. Clone o repositório e entre na pasta do projeto:

```powershell
git clone --branch evolution https://github.com/JulioCSSousa/back-ecommerce.git
cd back-ecommerce
docker compose up --build -d
```

Acesse <http://localhost:5000/swagger> e faça login como administrador com `admin@localhost.test` e `admin-local-demo`.

Para acompanhar os logs ou parar os containers:

```powershell
docker compose logs -f app
docker compose down
```

Os dados do banco permanecem no volume Docker ao parar os containers.

## Visual Studio ou terminal (sem Docker)

**Pré-requisitos:** .NET 8 SDK, MySQL 8 e Visual Studio com suporte a ASP.NET (opcional). Instale também o `dotnet-ef` 8, caso ainda não tenha:

```powershell
dotnet tool install --global dotnet-ef --version 8.0.0
```

### 1. Obter o código

```powershell
git clone --branch evolution https://github.com/JulioCSSousa/back-ecommerce.git
cd back-ecommerce
dotnet restore
```

### 2. Preparar o banco e a configuração

Inicie o MySQL e crie um banco, por exemplo `ecommerce_dev`. Na raiz do projeto, defina o ambiente e copie os modelos se os arquivos ainda não existirem:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
```

```powershell
if (-not (Test-Path .\appsettings.json)) { Copy-Item .\appsettings.json.example .\appsettings.json }
if (-not (Test-Path .\appsettings.Development.json)) { Copy-Item .\appsettings.Development.json.example .\appsettings.Development.json }
```

Abra `appsettings.Development.json` e substitua os valores entre `<...>`:

- `ConnectionStrings:LocalConnection`: servidor, porta, banco, usuário e senha do MySQL local criado no passo 2.
- `Jwt:JWT_KEY`: uma chave própria, forte e aleatória, com pelo menos 32 caracteres.
- `InitialAdmin:Email` e `InitialAdmin:Password`: dados do administrador inicial de desenvolvimento.
- `InitialAdmin:Name`: nome opcional do administrador.
- `Payment:Provider`: mantenha `Simulation` para usar o Pix simulado.

User Secrets e variáveis de ambiente, se configurados, podem sobrescrever os valores dos arquivos. O administrador é criado na primeira inicialização; alterar a senha no arquivo depois não muda a senha da conta existente.

### 3. Aplicar migrations

No mesmo terminal, execute:

```powershell
dotnet ef database update --project EcommerceApi.csproj --startup-project EcommerceApi.csproj
```

### 4. Executar a API

No Visual Studio, selecione `EcommerceApi`, escolha o perfil **http** e pressione **F5**. Ou use o terminal:

```powershell
dotnet run --launch-profile http
```

Acesse <http://localhost:5000/swagger>. Para autenticar, entre em `POST /api/accounts/login` com o administrador configurado e informe o token em **Authorize**.

## Testes automatizados

Para executar os testes pelo terminal, instale o .NET 8 SDK e execute na raiz do repositório:

```powershell
dotnet test .\SecurityTest\SecurityTest.csproj
```

Para gerar o relatório de cobertura Cobertura com Coverlet:

```powershell
dotnet test .\SecurityTest\SecurityTest.csproj --collect "XPlat Code Coverage" --results-directory .\TestResults
```

O caminho do arquivo `coverage.cobertura.xml` aparece na saída do comando.

## Integração Pix

O pagamento utilizado é uma simulação de Pix, sem cobrança real.