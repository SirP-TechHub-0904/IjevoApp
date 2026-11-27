using System.Text;
using Ijevo.Api.Hubs;
using Ijevo.Application.Interfaces;
using Ijevo.Application.Services;
using Ijevo.Infrastructure.Data;
using Ijevo.Infrastructure.Data.Services;
using Ijevo.Infrastructure.Plaid;
using Ijevo.Shared.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

// Load environment variables from .env file (traversing parent directories if run from subfolder)
DotNetEnv.Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables();

// 1. Core Services & Security
builder.Services.AddSingleton<IAesEncryptionService>(sp =>
{
    var configKey = builder.Configuration["Security:AesKey"] ?? string.Empty;
    return new AesEncryptionService(configKey);
});
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddSingleton<IOtpService, OtpService>();

// 1b. JWT Token Service
var jwtOptions = new JwtTokenOptions
{
    Key = builder.Configuration["Jwt:Key"] ?? string.Empty,
    Issuer = builder.Configuration["Jwt:Issuer"] ?? "https://secureijevo.ijevosend.com",
    Audience = builder.Configuration["Jwt:Audience"] ?? "https://ijevosend.com",
    AccessTokenExpirationMinutes = int.TryParse(builder.Configuration["Jwt:AccessTokenExpirationMinutes"], out var exp) ? exp : 60,
    RefreshTokenExpirationDays = int.TryParse(builder.Configuration["Jwt:RefreshTokenExpirationDays"], out var rExp) ? rExp : 30
};
builder.Services.AddSingleton(jwtOptions);
builder.Services.AddSingleton<ITokenService, JwtTokenService>();

// 1c. JWT Authentication & Authorization
if (string.IsNullOrWhiteSpace(jwtOptions.Key))
{
    throw new InvalidOperationException(
        "CRITICAL SECURITY CONFIGURATION ERROR: 'Jwt:Key' is missing. " +
        "Please configure Jwt__Key in your .env file or server environment variables.");
}

byte[] jwtKeyBytes;
try
{
    jwtKeyBytes = Convert.FromBase64String(jwtOptions.Key);
}
catch
{
    jwtKeyBytes = Encoding.UTF8.GetBytes(jwtOptions.Key);
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = false; // set to true in strict production
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = !string.IsNullOrWhiteSpace(jwtOptions.Issuer),
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = !string.IsNullOrWhiteSpace(jwtOptions.Audience),
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtKeyBytes),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

// 2. Database Context (MSSQL)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? "Server=(localdb)\\mssqllocaldb;Database=IjevoDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

builder.Services.AddDbContext<IjevoDbContext>((sp, options) =>
{
    options.UseSqlServer(connectionString);
});
builder.Services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<IjevoDbContext>());

// 2a. Application Business Services
builder.Services.AddScoped<IEmailService, Ijevo.Infrastructure.Data.Services.EmailService>();
builder.Services.AddScoped<IAuthService, Ijevo.Application.Services.AuthService>();
builder.Services.AddScoped<IWalletService, Ijevo.Application.Services.WalletService>();
builder.Services.AddScoped<IRecipientService, Ijevo.Application.Services.RecipientService>();
builder.Services.AddScoped<ITransferService, Ijevo.Application.Services.TransferService>();
builder.Services.AddScoped<IAdminService, Ijevo.Application.Services.AdminService>();
builder.Services.AddScoped<INotificationService, Ijevo.Application.Services.NotificationService>();
builder.Services.AddScoped<IReferralService, Ijevo.Application.Services.ReferralService>();
builder.Services.AddScoped<IPinService, Ijevo.Application.Services.PinService>();

// 2a-1. Background Workers (Transactional Outbox Dispatcher)
builder.Services.AddHostedService<Ijevo.Api.Workers.NotificationBackgroundDispatcher>();

// 2b. Banking & Open Banking Services (Plaid)
builder.Services.AddPlaidInfrastructure(builder.Configuration);

// 3. SignalR WebSockets (Instant Real-time Sync)
builder.Services.AddSignalR();

// 4. CORS for Flutter, Angular Portal & Website (Driven 100% by .env / Configuration)
var corsConfig = builder.Configuration["Cors:AllowedOrigins"] 
              ?? builder.Configuration["Cors__AllowedOrigins"];

string[] allowedOrigins;
if (!string.IsNullOrWhiteSpace(corsConfig))
{
    allowedOrigins = corsConfig.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
else
{
    allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
        ?? [
            "http://localhost:4200",
            "http://localhost:4300",
            "http://localhost:3000",
            "http://localhost:5261",
            "http://10.0.2.2:5261",
            "https://ijevosend.com",
            "https://www.ijevosend.com",
            "https://admin.ijevosend.com",
            "https://api.ijevosend.com"
        ];
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("IjevoCorsPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials(); // Required for SignalR WebSockets
    });
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Forwarded headers for Nginx reverse proxy
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("IjevoCorsPolicy");

app.UseAuthentication();
app.UseAuthorization();

// 5. Realtime SignalR Endpoint
app.MapHub<TransferHub>("/hubs/transfers");

// 6. Health & Info Endpoint
app.MapGet("/", () => Results.Redirect("/api/health"));
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "Ijevo Send Engine",
    version = "1.0.0",
    engine = ".NET 9",
    timestamp = DateTime.UtcNow
}));

app.MapControllers();

app.Run();
