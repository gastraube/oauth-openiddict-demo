using Microsoft.AspNetCore;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;
var builder = WebApplication.CreateBuilder(args);

// ─────────────────────────────────────────────────────────────
// 1) DbContext do EF Core (InMemory) — só pra OpenIddict
//    armazenar clients, scopes e tokens.
// ─────────────────────────────────────────────────────────────
builder.Services.AddDbContext<DbContext>(options =>
{
    options.UseInMemoryDatabase("openiddict-db");
    options.UseOpenIddict(); // registra as entidades do OpenIddict no contexto
});

// ─────────────────────────────────────────────────────────────
// 2) OpenIddict — configuração do Authorization Server
// ─────────────────────────────────────────────────────────────
builder.Services.AddOpenIddict()
    .AddCore(options =>
    {
        // Diz ao OpenIddict onde persistir os dados (usa o DbContext acima)
        options.UseEntityFrameworkCore()
               .UseDbContext<DbContext>();
    })
    .AddServer(options =>
    {
        // Qual endpoint expõe o /connect/token (padrão OAuth2)
        options.SetTokenEndpointUris("connect/token");

        // Permite o fluxo Client Credentials (machine-to-machine)
        options.AllowClientCredentialsFlow();

        // Registra o scope ""products.read", "products.write"" como válido
        options.RegisterScopes("products.read", "products.write");

        // Chaves efêmeras: geradas a cada startup, vivem só em memória.
        // Em produção: certificado X509 persistente, senão tokens emitidos
        // antes de um restart viram inválidos.
        options.AddEphemeralEncryptionKey()
               .AddEphemeralSigningKey();

        // CRUCIAL: por padrão OpenIddict *encripta* o access token (vira JWE),
        // o que impede outras APIs de validarem como JWT comum.
        // Desabilitando, o token fica como JWS (JWT assinado, não encriptado),
        // que é o formato que o Microsoft.AspNetCore.Authentication.JwtBearer espera.
        options.DisableAccessTokenEncryption();

        // Integra com o pipeline do ASP.NET Core e libera o endpoint de token
        options.UseAspNetCore()
               .EnableTokenEndpointPassthrough();
    });

// ─────────────────────────────────────────────────────────────
// 3) Hosted service que cria o client no banco no startup
// ─────────────────────────────────────────────────────────────
builder.Services.AddHostedService<ClientSeeder>();

var app = builder.Build();

// ─────────────────────────────────────────────────────────────
// 4) Handler do endpoint /connect/token
//    (Quando o client manda grant_type=client_credentials,
//     esse código gera e devolve o JWT.)
// ─────────────────────────────────────────────────────────────
app.MapPost("/connect/token", (HttpContext context) =>
{
    var request = context.GetOpenIddictServerRequest()
        ?? throw new InvalidOperationException("Request OIDC não encontrada.");

    if (!request.IsClientCredentialsGrantType())
        return Results.BadRequest(new { error = "unsupported_grant_type" });

    // Cria a identidade que vai ser embutida no token.
    // Como é client_credentials, não há "usuário" — o sujeito é o próprio client.
    var identity = new System.Security.Claims.ClaimsIdentity(
        OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
        Claims.Name,
        Claims.Role);

    identity.AddClaim(Claims.Subject, request.ClientId!);
    identity.AddClaim(Claims.Name, request.ClientId!);

    var principal = new System.Security.Claims.ClaimsPrincipal(identity);

    // Propaga os scopes pedidos para o token (se o client tiver permissão)
    principal.SetScopes(request.GetScopes());

    // Define em quais tokens cada claim deve aparecer (aqui: só no access token)
    foreach (var claim in principal.Claims)
        claim.SetDestinations(new[] { Destinations.AccessToken });

    // SignIn com o esquema do OpenIddict faz ele gerar e retornar o JWT
    return Results.SignIn(principal,
        authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
});

app.Run();


// ─────────────────────────────────────────────────────────────
// Seeder: registra o client "products-client" no startup
// ─────────────────────────────────────────────────────────────
public class ClientSeeder : IHostedService
{
    private readonly IServiceProvider _serviceProvider;
    public ClientSeeder(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DbContext>();
        await context.Database.EnsureCreatedAsync(cancellationToken);

        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        // Client "leitor" — só pode ler
        if (await manager.FindByClientIdAsync("products-reader", cancellationToken) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = "products-reader",
                ClientSecret = "reader-secret-123",
                DisplayName = "Products Reader (read-only)",
                Permissions =
                {
                    Permissions.Endpoints.Token,
                    Permissions.GrantTypes.ClientCredentials,
                    Permissions.Prefixes.Scope + "products.read"
                }
            }, cancellationToken);
        }

        // Client "admin" — pode ler E escrever
        if (await manager.FindByClientIdAsync("products-admin", cancellationToken) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = "products-admin",
                ClientSecret = "admin-secret-123",
                DisplayName = "Products Admin (read + write)",
                Permissions =
                {
                    Permissions.Endpoints.Token,
                    Permissions.GrantTypes.ClientCredentials,
                    Permissions.Prefixes.Scope + "products.read",
                    Permissions.Prefixes.Scope + "products.write"
                }
            }, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}