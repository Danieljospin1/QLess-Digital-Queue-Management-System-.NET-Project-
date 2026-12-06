
using DotNetEnv;
using QLess.Api.Data;
using Microsoft.AspNetCore.DataProtection;
using QLess.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;
using QLess.Api.Hubs;


// --------------------------------------------------
// 1. Create the application builder
// --------------------------------------------------

var builder = WebApplication.CreateBuilder(args);

// --------------------------------------------------
// 2. Load .env only outside automated testing
// --------------------------------------------------

// --------------------------------------------------
// 2. Load .env only outside automated testing
// --------------------------------------------------

if (!builder.Environment.IsEnvironment("Testing"))
{
    var directory = new DirectoryInfo(
        builder.Environment.ContentRootPath);

    while (directory != null)
    {
        var envPath = Path.Combine(directory.FullName, ".env");

        if (File.Exists(envPath))
        {
            Env.Load(envPath);
            break;
        }

        directory = directory.Parent;
    }

    // Always load environment variables into configuration.
    builder.Configuration.AddEnvironmentVariables();
}

// --------------------------------------------------
// 3. Register application services
// --------------------------------------------------

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSignalR();

// Swagger configuration
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer",
        new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your JWT access token."
        });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
});

// Database connection factory
builder.Services.AddSingleton<DbConnectionFactory>();

// Application services
builder.Services.AddScoped<MfaEnrollmentTokenService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<QueueDisplayService>();
builder.Services.AddScoped<QueueDisplayBroadcaster>();
builder.Services.AddScoped<CustomerNotificationBroadcaster>();

// --------------------------------------------------
// 4. CORS configuration
// --------------------------------------------------

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactFrontend", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:5173",
                "https://qless-digital-queue-management-system.onrender.com"
            )
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// --------------------------------------------------
// 5. Data Protection configuration
// --------------------------------------------------

var dataProtection = builder.Services
    .AddDataProtection()
    .SetApplicationName("QLess");

// During testing, use temporary key storage.
// Outside testing, persist keys in the .keys folder.

if (!builder.Environment.IsEnvironment("Testing"))
{
    var keyDirectory = Path.Combine(
        builder.Environment.ContentRootPath,
        ".keys");

    Directory.CreateDirectory(keyDirectory);

    dataProtection.PersistKeysToFileSystem(
        new DirectoryInfo(keyDirectory));
}

// --------------------------------------------------
// 6. JWT configuration
// --------------------------------------------------

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "JWT signing key is not configured.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "JWT issuer is not configured.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "JWT audience is not configured.");

var jwtKeyBytes = Convert.FromBase64String(jwtKey);

if (jwtKeyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "JWT signing key must contain at least 32 bytes.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];

                var requestPath = context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) &&
                    requestPath.StartsWithSegments("/hubs/queue"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,

                ValidateAudience = true,
                ValidAudience = jwtAudience,

                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),

                ValidateIssuerSigningKey = true,
                IssuerSigningKey =
                    new SymmetricSecurityKey(jwtKeyBytes),

                ValidAlgorithms = new[]
                {
                    SecurityAlgorithms.HmacSha256
                },

                RoleClaimType = "role",
                NameClaimType = "name"
            };
    });

builder.Services.AddAuthorization();

// --------------------------------------------------
// 7. Build the application
// --------------------------------------------------

var app = builder.Build();

// --------------------------------------------------
// 8. Middleware configuration
// --------------------------------------------------

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("ReactFrontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<QueueHub>("/hubs/queue");

// --------------------------------------------------
// 9. Run application
// --------------------------------------------------

app.Run();

// Required for WebApplicationFactory integration tests
public partial class Program { }
