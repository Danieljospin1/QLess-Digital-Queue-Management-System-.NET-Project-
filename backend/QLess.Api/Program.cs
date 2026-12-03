using DotNetEnv;
using QLess.Api.Data;
using Microsoft.AspNetCore.DataProtection;
using QLess.Api.Services;


// Find .env by searching the current directory and its parents.
// This works whether dotnet run is executed from the repository
// root or from the API project directory.
var directory = new DirectoryInfo(Directory.GetCurrentDirectory());

while (directory != null &&
       !File.Exists(Path.Combine(directory.FullName, ".env")))
{
    directory = directory.Parent;
}

if (directory != null)
{
    Env.Load(Path.Combine(directory.FullName, ".env"));
}

var builder = WebApplication.CreateBuilder(args);

// Register application services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Register database connection factory
builder.Services.AddSingleton<DbConnectionFactory>();
builder.Services.AddScoped<MfaEnrollmentTokenService>();

// CORS configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactFrontend", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

//  Persist the ASP.NET Data Protection keys

var keyDirectory = Path.Combine(
    builder.Environment.ContentRootPath,
    ".keys");

Directory.CreateDirectory(keyDirectory);

builder.Services
    .AddDataProtection()
    .SetApplicationName("QLess")
    .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("ReactFrontend");

app.UseAuthorization();

app.MapControllers();

app.Run();