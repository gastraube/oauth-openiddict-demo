# OAuth2 + OpenID Connect + JWT — Demo .NET 9

Projeto de estudo implementando o fluxo **Client Credentials** do OAuth 2.0 com JWT, usando OpenIddict como Authorization Server e `Microsoft.AspNetCore.Authentication.JwtBearer` na resource API.

> ⚠️ **Apenas para fins didáticos.** Os client secrets estão hardcoded no código (`ClientSeeder.cs`) propositalmente, pra simplificar o setup. Em produção, jamais faça isso — use `dotnet user-secrets`, variáveis de ambiente, Azure Key Vault, etc.

## Estrutura

- **AuthServer** (`https://localhost:5001`) — Identity Provider com OpenIddict. Emite JWTs assinados.
- **ProductsApi** (`https://localhost:5002`) — API REST de produtos. Valida JWTs via discovery do AuthServer.

## Como rodar

Requer .NET 9 SDK e o certificado de dev confiado (`dotnet dev-certs https --trust`).

Em dois terminais separados:

\`\`\`powershell
# Terminal 1
cd AuthServer
dotnet run

# Terminal 2
cd ProductsApi
dotnet run
\`\`\`

## Clients de exemplo

| ClientId | Secret | Scopes | Pode |
|---|---|---|---|
| `products-reader` | `reader-secret-123` | `products.read` | Listar produtos |
| `products-admin` | `admin-secret-123` | `products.read`, `products.write` | Listar e criar produtos |

## Como testar

\`\`\`powershell
# Pega um token (admin)
$token = (Invoke-RestMethod -Method Post -Uri https://localhost:5001/connect/token `
  -ContentType "application/x-www-form-urlencoded" `
  -Body "grant_type=client_credentials&client_id=products-admin&client_secret=admin-secret-123&scope=products.read products.write" `
  -SkipCertificateCheck).access_token

# Lista produtos
Invoke-RestMethod https://localhost:5002/products `
  -Headers @{ Authorization = "Bearer $token" } `
  -SkipCertificateCheck
\`\`\`

## Conceitos aplicados

- OAuth 2.0 — fluxo Client Credentials
- OpenID Connect — discovery document, JWKS
- JWT (RFC 7519) — assinatura RS256, claims padrão (iss, sub, exp, scope)
- Autorização baseada em scopes — policies no ASP.NET Core
- Validação de token via discovery (zero acoplamento com o IdP)