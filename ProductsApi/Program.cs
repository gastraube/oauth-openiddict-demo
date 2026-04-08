using Microsoft.AspNetCore.Authentication.JwtBearer;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = "https://localhost:5001";
        options.TokenValidationParameters.ValidateIssuer = true;
        options.TokenValidationParameters.ValidateAudience = false;
        options.RequireHttpsMetadata = true;
    });

builder.Services.AddAuthorization(options =>
{
    // Policy "CanRead": exige claim scope contendo "products.read"
    options.AddPolicy("CanRead", policy =>
        policy.RequireAssertion(ctx =>
            ctx.User.HasClaim(c => c.Type == "scope" && c.Value.Split(' ').Contains("products.read"))));

    // Policy "CanWrite": exige claim scope contendo "products.write"
    options.AddPolicy("CanWrite", policy =>
        policy.RequireAssertion(ctx =>
            ctx.User.HasClaim(c => c.Type == "scope" && c.Value.Split(' ').Contains("products.write"))));
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthentication();
app.UseAuthorization();

var products = new List<Product>
{
    new(1, "Teclado Mecânico", 450.00m),
    new(2, "Mouse Gamer", 280.00m),
    new(3, "Monitor Ultrawide 34\"", 3200.00m),
    new(4, "Headset 7.1", 650.00m)
};

app.MapGet("/products", () => products)
     .RequireAuthorization("CanRead");

app.MapGet("/products/{id:int}", (int id) =>
{
    var product = products.FirstOrDefault(p => p.Id == id);
    return product is null ? Results.NotFound() : Results.Ok(product);
})
  .RequireAuthorization("CanRead");

app.MapPost("/products", (Product product) =>
{
    var newId = products.Max(p => p.Id) + 1;
    var created = product with { Id = newId };
    products.Add(created);
    return Results.Created($"/products/{newId}", created);
})
.RequireAuthorization("CanWrite");

app.Run();

public record Product(int Id, string Name, decimal Price);