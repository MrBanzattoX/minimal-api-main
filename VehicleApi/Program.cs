using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Configura EF Core InMemory
builder.Services.AddDbContext<VehicleDbContext>(opt => opt.UseInMemoryDatabase("VehicleDb"));

// Configura JWT
var key = Encoding.ASCII.GetBytes("MinhaChaveSecretaSuperSegura123!");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ClockSkew = TimeSpan.Zero
    };
});

// Swagger com suporte a JWT
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Insira o token JWT assim: Bearer {token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme 
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthentication();
app.UseAuthorization();

// Usuários admin (em memória)
var admins = new List<Admin>
{
    new Admin { Username = "admin", Password = "senha123" }
};

// Endpoints

app.MapPost("/login", (Admin login) =>
{
    var user = admins.FirstOrDefault(u => u.Username == login.Username && u.Password == login.Password);
    if (user == null)
        return Results.Unauthorized();

    var tokenHandler = new JwtSecurityTokenHandler();
    var tokenDescriptor = new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, user.Username) }),
        Expires = DateTime.UtcNow.AddHours(1),
        SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
    };

    var token = tokenHandler.CreateToken(tokenDescriptor);
    var jwt = tokenHandler.WriteToken(token);

    return Results.Ok(new { Token = jwt });
});

app.MapGet("/vehicles", async (VehicleDbContext db) =>
    await db.Vehicles.ToListAsync())
    .RequireAuthorization();

app.MapGet("/vehicles/{id:int}", async (int id, VehicleDbContext db) =>
    await db.Vehicles.FindAsync(id) is Vehicle vehicle
        ? Results.Ok(vehicle)
        : Results.NotFound())
    .RequireAuthorization();

app.MapPost("/vehicles", async (Vehicle vehicle, VehicleDbContext db) =>
{
    db.Vehicles.Add(vehicle);
    await db.SaveChangesAsync();
    return Results.Created($"/vehicles/{vehicle.Id}", vehicle);
})
.RequireAuthorization();

app.MapPut("/vehicles/{id:int}", async (int id, Vehicle updatedVehicle, VehicleDbContext db) =>
{
    var vehicle = await db.Vehicles.FindAsync(id);
    if (vehicle == null) return Results.NotFound();

    vehicle.Make = updatedVehicle.Make;
    vehicle.Model = updatedVehicle.Model;
    vehicle.Year = updatedVehicle.Year;

    await db.SaveChangesAsync();
    return Results.NoContent();
})
.RequireAuthorization();

app.MapDelete("/vehicles/{id:int}", async (int id, VehicleDbContext db) =>
{
    var vehicle = await db.Vehicles.FindAsync(id);
    if (vehicle == null) return Results.NotFound();

    db.Vehicles.Remove(vehicle);
    await db.SaveChangesAsync();
    return Results.NoContent();
})
.RequireAuthorization();

app.Run();