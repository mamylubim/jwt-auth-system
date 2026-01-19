using System.Text;
using BusinessLogic.Helpers;
using BusinessLogic.Interfaces;
using BusinessLogic.Models.Account;
using BusinessLogic.Services;
using DataAccess;
using DataAccess.Repositories;
using Domain.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.IO;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "JWT Auth API", Version = "v1" });
    
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token in the text input below.",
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
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Database
var dbPath = Path.Combine(Directory.GetCurrentDirectory(), "jwt_auth.db");
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? $"Data Source={dbPath}";

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));

// Repositories
builder.Services.AddScoped<IUserRepository, UserRepository>();

// Business Logic Services
var jwtSecret = builder.Configuration["JwtSettings:Secret"] 
    ?? "your-super-secret-key-that-is-at-least-32-characters-long!!";
var jwtExpirationMinutes = int.Parse(builder.Configuration["JwtSettings:ExpirationMinutes"] ?? "15");

builder.Services.AddScoped<JwtUtils>(sp => new JwtUtils(jwtSecret, jwtExpirationMinutes));
builder.Services.AddScoped<IAccountService, AccountService>();

// Email Service Configuration
builder.Services.AddScoped<IEmailService>(sp =>
{
    var config = builder.Configuration;
    return new EmailService(
        smtpServer: config["EmailSettings:SmtpServer"] ?? "smtp.gmail.com",
        smtpPort: int.Parse(config["EmailSettings:SmtpPort"] ?? "587"),
        smtpUsername: config["EmailSettings:SmtpUsername"] ?? "",
        smtpPassword: config["EmailSettings:SmtpPassword"] ?? "",
        fromEmail: config["EmailSettings:FromEmail"] ?? "",
        fromName: config["EmailSettings:FromName"] ?? "JWT Auth System"
    );
});

// JWT Authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(jwtSecret)),
            ValidateIssuer = false,
            ValidateAudience = false,
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        policy =>
        {
            policy.WithOrigins("http://localhost:5000", "http://127.0.0.1:5000", 
                               "http://localhost:63342", "http://127.0.0.1:63342",
                               "file://", "null")
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Migrate database on startup
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.Migrate();
}

app.Run();
