using System.Text;
using comandaAPI.Infrastructure.Configuration;
using comandaAPI.Infrastructure.Data;
using comandaAPI.Infrastructure.Data.Context;
using comandaAPI.Infrastructure.Data.Entities;
using comandaAPI.Services;
using comandaAPI.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using comandaAPI.Middlewares;
using comandaAPI.Infrastructure.Repositories;
using comandaAPI.Domain.Exception;
using comandaAPI.Infrastructure.Data.Seed;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>();
}

RequiredSettings.Validate(builder.Configuration, builder.Environment);

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<ComandaDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Comanda")));

builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddScoped<IComandaService, ComandaService>();

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<ComandaDbContext>()
    .AddDefaultTokenProviders();

var jwtSettings = builder.Configuration.GetSection("JWT");
var secretKey = jwtSettings["SecretKey"]!;

builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.SaveToken = true;
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue("accessToken", out var token))
                {
                    context.Token = token;
                }
                return Task.CompletedTask;
            }
        };
        options.TokenValidationParameters = new TokenValidationParameters()
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings["ValidIssuer"],
            ValidateAudience = true,
            ValidAudience = jwtSettings["ValidAudience"],
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddScoped<ITokenService, TokenService>();

builder.Services.AddLoginRateLimit(
    builder.Configuration.GetValue<int>("LoginRateLimit:MaxAttempts"),
    TimeSpan.FromMinutes(builder.Configuration.GetValue<int>("LoginRateLimit:WindowInMinutes")));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(15);
});

var app = builder.Build();

//seed
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    await DatabaseCheck.EnsureUpToDateAsync(services.GetRequiredService<ComandaDbContext>());

    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    var configuration = services.GetRequiredService<IConfiguration>();

    await IdentitySeeder.SeedAsync(
        userManager,
        roleManager,
        configuration);
}

// Must run before everything else: a blocked network does not even receive the login page.
app.UseAllowedIps();

// Blocks inline and third-party scripts on the frontend, so injected content cannot run.
const string contentSecurityPolicy =
    "default-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

// Must run before UseStaticFiles: makes "/" serve index.html.
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
        context.Context.Response.Headers.ContentSecurityPolicy = contentSecurityPolicy
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

app.ConfigureExceptionHandler();

app.MapControllers();

await app.RunAsync();

public partial class Program { }
