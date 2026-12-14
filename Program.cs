using appointmentApp.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using DotNetEnv;
using Microsoft.AspNetCore.DataProtection;
using EcommerceApi.Application.Services.EfiService.PixService;
using EcommerceApi.Application.Services.OrderServices;
using EcommerceApi.Application.Services.Payment;
using EcommerceApi.Infraestructure.Interfaces;
using EcommerceApi.Infraestructure.Repository;
using Microsoft.OpenApi.Models;

namespace EcommerceApi
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            // Inicializando o builder da aplicação
            var builder = WebApplication.CreateBuilder(args);

            // Configuração de URL
            builder.WebHost.UseUrls("http://+:5000");

            var jwtKey = builder.Configuration["Jwt:JWT_KEY"];

            // Seleciona o banco conforme o ambiente da aplicação.
            var connectionStringName = builder.Environment.IsDevelopment()
                ? "LocalConnection"
                : builder.Environment.IsProduction()
                    ? "AivenConnection"
                    : throw new InvalidOperationException(
                        $"Não há connection string configurada para o ambiente '{builder.Environment.EnvironmentName}'.");

            var connectionString = builder.Configuration.GetConnectionString(connectionStringName)
                ?? throw new InvalidOperationException(
                    $"A connection string '{connectionStringName}' não foi configurada.");

            // Configuração do DbContext
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

            // Serviços básicos da API
            builder.Services.AddControllers();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(options =>
            {
                options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Cole aqui o JWT obtido no login."
                });

                options.AddSecurityRequirement(new OpenApiSecurityRequirement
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

            var paymentProvider = builder.Configuration["Payment:Provider"] ?? "Efi";
            if (string.Equals(paymentProvider, "Simulation", StringComparison.OrdinalIgnoreCase))
            {
                if (!builder.Environment.IsDevelopment())
                {
                    throw new InvalidOperationException("O provedor Pix simulado só pode ser selecionado no ambiente Development.");
                }

                builder.Services.AddScoped<IPixPaymentService, SimulatedPixPaymentService>();
            }
            else if (string.Equals(paymentProvider, "Efi", StringComparison.OrdinalIgnoreCase))
            {
                builder.Services.AddScoped<IPixPaymentService, EfiPixPaymentService>();
            }
            else
            {
                throw new InvalidOperationException($"Provedor de pagamento '{paymentProvider}' inválido. Use 'Efi' ou 'Simulation'.");
            }

            // Injeção de dependências de Repositórios e Serviços
            builder.Services.AddScoped<IProductRepository, ProductRepository>();
            builder.Services.AddScoped<IOrderRepository, OrderRepository>();
            builder.Services.AddScoped<IOrderService, OrderService>();
            builder.Services.AddScoped<IProductService, ProductService>();
            builder.Services.AddScoped<TokenService>();
            builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
            builder.Services.AddSingleton<EfiAuthService>();
            builder.Services.AddHttpClient<EfiPixService>();
            

            // Configuração de proteção de dados (sem persistência em arquivos)
            builder.Services.AddDataProtection()
                .SetApplicationName("EcommerceApi");

            // Configuração do Identity para autenticação de usuários
            builder.Services.AddIdentity<User, IdentityRole>(options =>
            {
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 6;
                options.Password.RequiredUniqueChars = 1;
            })
            .AddEntityFrameworkStores<AppDbContext>() // Adiciona suporte ao banco de dados
            .AddDefaultTokenProviders();

            // Configuração da autenticação JWT
            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    if (string.IsNullOrEmpty(jwtKey))
                    {
                        throw new ArgumentException("JWT key is null or empty");
                    }

                    options.RequireHttpsMetadata = true;
                    options.SaveToken = true;
                    options.MapInboundClaims = false;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
                        ValidateIssuer = false,
                        ValidateAudience = false,
                        NameClaimType = "sub",
                        RoleClaimType = "role",
                        ClockSkew = TimeSpan.Zero
                    };
                });

            builder.Services.AddCors(options =>
            {
                options.AddPolicy("Frontend", policy =>
                {
                    policy.AllowAnyOrigin()
                          .AllowAnyMethod()
                          .AllowAnyHeader();
                });
            });
            
            
            // Construa a aplicação
            var app = builder.Build();

            // Inicializar roles no banco de dados
            using (var scope = app.Services.CreateScope())
            {
                var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                await RoleInitializer.SeedRolesAsync(roleManager);
                await SeedInitialAdminAsync(scope.ServiceProvider, builder.Configuration);
            }

            // Configurar o pipeline HTTP
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }
            else
            {
                app.UseHsts();
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            // Configuração de middlewares
            app.UseRouting();
            app.UseCors("Frontend");
            app.UseAuthentication();
            app.UseAuthorization();

            // Mapear os controllers
            app.MapControllers();

            // Rodar a aplicação
            app.Run();
        }

        private static async Task SeedInitialAdminAsync(IServiceProvider services, IConfiguration configuration)
        {
            var email = configuration["InitialAdmin:Email"];
            var password = configuration["InitialAdmin:Password"];
            var name = configuration["InitialAdmin:Name"];

            if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException("InitialAdmin:Email and InitialAdmin:Password must both be configured.");
            }

            var userManager = services.GetRequiredService<UserManager<User>>();
            var admin = await userManager.FindByEmailAsync(email);
            if (admin == null)
            {
                admin = new User(string.IsNullOrWhiteSpace(name) ? email : name, email, string.Empty)
                {
                    UserName = email,
                    Email = email
                };

                var createResult = await userManager.CreateAsync(admin, password);
                if (!createResult.Succeeded)
                {
                    var errors = string.Join("; ", createResult.Errors.Select(error => error.Description));
                    throw new InvalidOperationException($"Failed to create the initial administrator: {errors}");
                }
            }

            if (!await userManager.IsInRoleAsync(admin, "Admin"))
            {
                var roleResult = await userManager.AddToRoleAsync(admin, "Admin");
                if (!roleResult.Succeeded)
                {
                    var errors = string.Join("; ", roleResult.Errors.Select(error => error.Description));
                    throw new InvalidOperationException($"Failed to assign the initial administrator role: {errors}");
                }
            }
        }
    }
}
