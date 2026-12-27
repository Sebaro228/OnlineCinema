using Azure.Identity;
using Azure.Storage.Blobs;
using BLL.Clients;
using BLL.Hubs;
using BLL.Interfaces;
using BLL.Services;
using CinemaProject.Mapper;
using DAL.Context;
using DAL.Interfaces;
using DAL.Repository;
using DAL.Seeder;
using Domain.Models;
using Domain.Policies.Handlers;
using Domain.Policies.Requirements;
using FFMpegCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Resend;
using Serilog;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

Serilog.Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File("logs/log-.txt", rollingInterval: RollingInterval.Day)
    .WriteTo.Seq("http://localhost:7023")
    .CreateLogger();

builder.Host.UseSerilog();

// Add services to the container.

builder.Services.AddControllers();

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();

if (builder.Environment.IsDevelopment())
{
    var keyVaultUri = new Uri("https://forcinemaproject.vault.azure.net/");
    builder.Configuration.AddAzureKeyVault(
        keyVaultUri,
        new DefaultAzureCredential()
    );
}

builder.Services.AddSingleton(serviceProvider =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();

    var connectionString =
        configuration["Storage:ConnectionString"]
        ?? throw new InvalidOperationException(
            "Storage connection string is not configured.");

    return new BlobServiceClient(connectionString);
});

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "JWT Authorization header using the Bearer scheme."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddDbContext<CinemaContext>(opts =>
    opts.UseSqlServer(
        builder.Configuration.GetConnectionString("CinemaDBReserve1"),
        sqlOpts => sqlOpts.EnableRetryOnFailure()
    ));

var key = builder.Configuration["Jwt:Key"];
var emailKey = builder.Configuration["Resend:ApiKey"];

builder.Services.AddIdentity<User, IdentityRole>(options =>
{
    options.SignIn.RequireConfirmedEmail = true;
})
    .AddEntityFrameworkStores<CinemaContext>()
    .AddDefaultTokenProviders();

builder.Services.AddAutoMapper(
    cfg => { },
    typeof(CinemaMapperProfile)
);

builder.Services.AddResend(options =>
{
    options.ApiToken = emailKey;
});

builder.Services.AddSingleton<IAuthorizationHandler, AllowVideoHandler>();

//builder.Services.AddScoped<IService<Film>, FilmService>();
//builder.Services.AddScoped<IRepository<Film>, FilmRepository>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IService<User>, UserService>();
builder.Services.AddScoped<IRepository<RefreshToken>, RefreshTokenRepository>();
builder.Services.AddScoped<IRepository<User>, UserRepository>();

builder.Services.AddScoped<IFilmService, FilmService>();
builder.Services.AddScoped<IFilmSearchService, FilmSearchService>();
builder.Services.AddScoped<IFilmRepository, FilmRepository>();
builder.Services.AddScoped<IParticipantRepository, ParticipantRepository>();
builder.Services.AddScoped<IParticipantService, ParticipantService>();
builder.Services.AddScoped<IFilmParticipationRepository, FilmParticipationRepository>();
builder.Services.AddScoped<IFilmParticipationService, FilmParticipationService>();
builder.Services.AddScoped<IFavoritesService, FavoritesService>();

builder.Services.AddScoped<IRepository<Ticket>, TicketRepository>();
builder.Services.AddScoped<IService<Ticket>, TicketService>();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
builder.Services.AddScoped<IRepository<Subscription>, SubscriptionRepository>();
builder.Services.AddScoped<IRepository<Tariff>, TariffRepository>();
builder.Services.AddScoped<ITariffService, TariffService>();

builder.Services.AddScoped<IFilmTimecodeRepository, FilmTimecodeRepository>();
builder.Services.AddScoped<IFilmTimecodeService, FilmTimecodeService>();

builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<RefreshTokenRepository>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<UserRepository>();
builder.Services.AddScoped<GeminiClient>();
builder.Services.AddScoped<TicketService>();
builder.Services.AddScoped<SupportFileService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddTransient<EmailService>();

builder.Services.AddSignalR(o => o.MaximumReceiveMessageSize = 100 * 1024 * 1024);
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
            System.Text.Encoding.UTF8.GetBytes(key)
        ),
        ClockSkew = TimeSpan.Zero,
        RoleClaimType = ClaimTypes.Role
    };
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(
                "https://cinema-frontend-black.vercel.app",
                "http://localhost:5173/"
              )
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AllowVideo", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.AddRequirements(new AllowVideoRequirement());
    });
});

GlobalFFOptions.Configure(new FFOptions
{
    BinaryFolder = Path.Combine(
        AppContext.BaseDirectory, "FFmpeg")
});

var app = builder.Build();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exceptionFeature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        if (exceptionFeature != null)
        {
            var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
            logger.LogError(exceptionFeature.Error, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        }
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsync("An unexpected error occurred.");
    });
});

app.UseSerilogRequestLogging();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        await DbSeeder.SeedRolesAsync(services);
        await DbSeeder.SeedStandartLevelAsync(services, builder.Configuration);
        await DbSeeder.SeedProLevelAsync(services, builder.Configuration);
        await DbSeeder.SeedAdminUserAsync(services, builder.Configuration);
        app.Logger.LogInformation("Database seeding completed");
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Database seeding failed");
        throw;
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Cinema API V1");
        c.RoutePrefix = string.Empty; 
    });
}

app.UseHttpsRedirection();

app.UseCors("Frontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ChatHub>("/chatHub");

try
{
    app.Logger.LogInformation("Application starting");
    app.Run();
}
catch (Exception ex)
{
    Serilog.Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Serilog.Log.CloseAndFlush();
}
