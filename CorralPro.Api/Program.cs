using System.Text;
using System.Text.Json.Serialization;
using CorralPro.Api.Filters;
using CorralPro.Api.Middleware;
using CorralPro.Api.Security;
using CorralPro.Api.Services;
using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Application.Mappings;
using CorralPro.Application.Validators;
using CorralPro.Infrastructure;
using CorralPro.Infrastructure.Persistence;
using FluentValidation;
using Mapster;
using MapsterMapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

var renderPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(renderPort) &&
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{renderPort}");
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();

var typeAdapterConfig = TypeAdapterConfig.GlobalSettings;
typeAdapterConfig.Scan(typeof(MappingConfig).Assembly);
builder.Services.AddSingleton(typeAdapterConfig);
builder.Services.AddScoped<IMapper, ServiceMapper>();

builder.Services.AddScoped<IValidator<RegisterFarmRequest>, RegisterFarmRequestValidator>();
builder.Services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
builder.Services.AddScoped<IValidator<UpdateFarmBrandingRequest>, UpdateFarmBrandingRequestValidator>();
builder.Services.AddScoped<IValidator<CreateFarmUserRequest>, CreateFarmUserRequestValidator>();
builder.Services.AddScoped<IValidator<UpdateFarmUserRequest>, UpdateFarmUserRequestValidator>();
builder.Services.AddInfrastructure(builder.Configuration);

var jwtSecret = builder.Configuration["JWT_SECRET"]
    ?? builder.Configuration["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret))
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("JWT_SECRET environment variable is required outside Development.");
    }
    jwtSecret = "CorralPro_Dev_Only_Jwt_Secret_Key_Change_In_Prod_32Chars!";
}
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "CorralPro.Api";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "CorralPro.Clients";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddSingleton<IAuthorizationHandler, SuperAdminAuthorizationHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireSuperAdmin", policy =>
        policy.AddRequirements(new SuperAdminRequirement()));
});
builder.Services.AddCors(options =>
{
    options.AddPolicy("WebDashboard", policy =>
    {
        var envOrigins = builder.Configuration["CORS_ALLOWED_ORIGINS"];
        var origins = (!string.IsNullOrWhiteSpace(envOrigins)
            ? envOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
              ?? ["http://localhost:4200"])
            .Select(o => o.TrimEnd('/'))
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});
builder.Services.AddScoped<SubscriptionGuardFilter>();
builder.Services.AddControllers(options => options.Filters.AddService<SubscriptionGuardFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "CorralPro API",
        Version = "v1",
        Description = "SaaS Ganadero Offline-First & ERP-Ready (DP Software Solutions)"
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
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

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CorralDbContext>();
    if (db.Database.IsRelational())
    {
        await db.Database.MigrateAsync();
    }

    var whatsAppOptions = scope.ServiceProvider.GetService<SupportWhatsAppOptions>();
    await SystemSettingsSeeder.SeedDefaultsAsync(db, whatsAppOptions);

    if (builder.Configuration.GetValue<bool>("SEED_DEMO_DATA"))
    {
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        await DemoDataSeeder.SeedAsync(db, hasher);
    }
}

app.UseCors("WebDashboard");
app.UseMiddleware<ApiExceptionMiddleware>();

if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("ENABLE_SWAGGER"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
