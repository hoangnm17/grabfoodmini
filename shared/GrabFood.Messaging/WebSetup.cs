using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using GrabFood.Contracts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace GrabFood.Messaging;

public static class WebSetup
{
    public static void AddServiceInfrastructure<TDb, THandler>(
        this WebApplicationBuilder builder,
        string service
    )
        where TDb : DbContext
        where THandler : class, IEventHandler
    {
        builder.Configuration["ServiceName"] = service;
        var cs =
            builder.Configuration["DB_CONNECTION_STRING"]
            ?? builder.Configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DB_CONNECTION_STRING required");
        builder.Services.AddDbContext<TDb>(o => o.UseSqlServer(cs));
        builder.Services.AddScoped<IMessageStore, EfMessageStore<TDb>>();
        builder.Services.AddScoped<IEventWriter>(p => p.GetRequiredService<IMessageStore>());
        builder.Services.AddScoped<ILocalTransaction>(p => p.GetRequiredService<IMessageStore>());
        builder.Services.AddScoped<IEventHandler, THandler>();
        builder.Services.AddSingleton<TransportState>();
        builder.Services.AddHostedService<RabbitTransport>();
        var rsa = RSA.Create();
        rsa.ImportFromPem(
            File.ReadAllText(
                builder.Configuration["JWT_PUBLIC_KEY_FILE"]
                    ?? throw new InvalidOperationException("JWT_PUBLIC_KEY_FILE required")
            )
        );
        builder
            .Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new()
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new RsaSecurityKey(rsa),
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    ValidateIssuer = true,
                    ValidIssuer = builder.Configuration["JWT_ISSUER"] ?? "grabfood-auth",
                    ValidateAudience = true,
                    ValidAudience = builder.Configuration["JWT_AUDIENCE"] ?? "grabfood-api",
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.FromSeconds(10),
                    NameClaimType = "sub",
                    RoleClaimType = "role",
                };
                o.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        if (
                            string.IsNullOrWhiteSpace(context.Principal?.FindFirstValue("sub"))
                            || context.Principal?.FindFirstValue("purpose") != "access"
                        )
                            context.Fail("Invalid access claims");
                        return Task.CompletedTask;
                    },
                };
            });
        builder.Services.AddAuthorization(o =>
        {
            o.AddPolicy(
                "customer",
                p => p.RequireAuthenticatedUser().RequireRole("customer", "admin")
            );
            o.AddPolicy("admin", p => p.RequireAuthenticatedUser().RequireRole("admin"));
        });
        builder.Services.AddCors(o =>
            o.AddDefaultPolicy(p =>
                p.WithOrigins(
                        (builder.Configuration["CORS_ORIGINS"] ?? "http://localhost:5173").Split(
                            ','
                        )
                    )
                    .AllowAnyHeader()
                    .AllowAnyMethod()
            )
        );
        builder.Services.ConfigureHttpJsonOptions(o =>
            o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        );
    }

    public static async Task Initialize<TDb>(this WebApplication app)
        where TDb : DbContext
    {
        using var scope = app.Services.CreateScope();
        if (app.Configuration["AUTO_MIGRATE"] == "true")
            await scope.ServiceProvider.GetRequiredService<TDb>().Database.MigrateAsync();
        app.Use(
            async (ctx, next) =>
            {
                try
                {
                    await next();
                }
                catch (ArgumentException e)
                {
                    ctx.Response.StatusCode = 400;
                    await ctx.Response.WriteAsJsonAsync(new { message = e.Message });
                }
                catch (UnauthorizedAccessException)
                {
                    ctx.Response.StatusCode = 403;
                }
                catch (InvalidOperationException e)
                {
                    ctx.Response.StatusCode = 409;
                    await ctx.Response.WriteAsJsonAsync(new { message = e.Message });
                }
            }
        );
        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/health/live", () => Results.Ok(new { status = "alive" }));
        app.MapGet(
            "/health/ready",
            (Func<IServiceProvider, CancellationToken, Task<IResult>>)Ready<TDb>
        );
    }

    static async Task<IResult> Ready<TDb>(IServiceProvider services, CancellationToken ct)
        where TDb : DbContext =>
        services.GetRequiredService<TransportState>().Connected
        && await services.GetRequiredService<TDb>().Database.CanConnectAsync(ct)
            ? Results.Ok(new { status = "ready" })
            : Results.StatusCode(503);
}
