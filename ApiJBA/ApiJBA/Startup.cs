using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;
using System;

namespace ApiJBA
{
    /// <summary>
    /// Configuración de los servicios del sistema y del pipeline de solicitudes HTTP.
    /// </summary>
    public class Startup
    {
        /// <summary>
        /// Inicializa una nueva instancia de la clase <see cref="Startup"/>.
        /// </summary>
        /// <param name="configuration">Propiedades de configuración del sistema (appsettings.json).</param>
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        /// <summary>
        /// Representa la configuración cargada del archivo de configuración (appsettings.json, secrets, variables de entorno).
        /// </summary>
        public IConfiguration Configuration { get; }

        /// <summary>
        /// Configura los servicios de inyección de dependencias (DI) de la aplicación.
        /// Este método es llamado por el runtime antes del método Configure.
        /// </summary>
        /// <param name="services">Colección de servicios a registrar.</param>
        public void ConfigureServices(IServiceCollection services)
        {
            // Registrar ApplicationDbContext con Pooling para maximizar el rendimiento en CPU de pocos recursos.
            // El DbContext Pooling reutiliza instancias de DbContext para evitar la sobrecarga de creación constante.
            services.AddDbContextPool<ApplicationDbContext>(options =>
                options.UseSqlServer(Configuration.GetConnectionString("DefaultConnection")));

            // Configurar los controladores ignorando los ciclos de referencia en JSON.
            // Es vital cuando se trabaja con relaciones bidireccionales en EF Core (evita excepciones de serialización infinita).
            services.AddControllers().AddJsonOptions(x =>
                x.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);

            // Generador de Swagger para la documentación interactiva de la API
            services.AddSwaggerGen(c =>
            {
                // Definición del esquema de seguridad Bearer (JWT) para las pruebas en la UI de Swagger
                c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
                    Scheme = "Bearer",
                    BearerFormat = "JWT",
                    In = Microsoft.OpenApi.Models.ParameterLocation.Header,
                    Description = "Ingrese 'Bearer' [espacio] y luego su token.\r\n\r\nEjemplo: \"Bearer 12345abcdef\""
                });
                c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
                {
                    {
                        new Microsoft.OpenApi.Models.OpenApiSecurityScheme
                        {
                            Reference = new Microsoft.OpenApi.Models.OpenApiReference
                            {
                                Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                                Id = "Bearer"
                            }
                        },
                        new string[] {}
                    }
                });
            });

            // Configuración del Middleware de Autenticación JWT
            services.AddAuthentication(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = Configuration["Jwt:Issuer"],
                        ValidAudience = Configuration["Jwt:Audience"],
                        IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(Configuration["Jwt:Key"] ?? "")),
                        // ClockSkew = TimeSpan.Zero es fundamental para que la expiración del token
                        // ocurra exactamente a los 5 minutos sin agregar la tolerancia por defecto de 5 minutos adicionales de .NET.
                        ClockSkew = TimeSpan.Zero 
                    };
                });

            // Configuración de Políticas de Autorización basadas en Claims de Nivel de Rango
            services.AddAuthorization(options =>
            {
                // Política "NivelOperativo": Permite acceso al personal de niveles operativos (Secretarias, Subdirectores, Directores y Sistemas - Niveles 7 al 10)
                options.AddPolicy("NivelOperativo", policy =>
                    policy.RequireAssertion(context =>
                    {
                        var nivelClaim = context.User.FindFirst("Nivel");
                        if (nivelClaim != null && int.TryParse(nivelClaim.Value, out int nivel))
                        {
                            return nivel >= 7 && nivel <= 10;
                        }
                        return false;
                    }));

                // Política "NivelAdministrador": Restringe el acceso a directores y sistemas (Niveles 9 y 10) para operaciones administrativas críticas
                options.AddPolicy("NivelAdministrador", policy =>
                    policy.RequireAssertion(context =>
                    {
                        var nivelClaim = context.User.FindFirst("Nivel");
                        if (nivelClaim != null && int.TryParse(nivelClaim.Value, out int nivel))
                        {
                            return nivel >= 9;
                        }
                        return false;
                    }));
            });

            // Configuración de AutoMapper buscando los perfiles de mapeo (ej. AutoMapperProfiles) en el ensamblado del Startup
            services.AddAutoMapper(typeof(Startup));

            // Configurar CORS para permitir solicitudes desde el Frontend sin restricciones de origen (ideal para desarrollo y despliegues mixtos)
            services.AddCors(options =>
            {
                options.AddDefaultPolicy(policyBuilder =>
                {
                    policyBuilder.AllowAnyOrigin()
                                 .AllowAnyMethod()
                                 .AllowAnyHeader();
                });
            });
        }

        /// <summary>
        /// Configura el pipeline de procesamiento de solicitudes HTTP de la aplicación (Middlewares).
        /// </summary>
        /// <param name="app">Provee mecanismos para configurar la tubería de peticiones de la app.</param>
        /// <param name="env">Detalla información del entorno de ejecución de la app.</param>
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            // Habilitar Swagger solo en entorno de desarrollo para explorar endpoints de forma visual
            if (env.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            // app.UseHttpsRedirection(); // Deshabilitado: no hay certificado ni puerto HTTPS local configurado, evita bloqueos innecesarios en peticiones HTTP puras.

            // CORS se ejecuta antes del enrutamiento para asegurar que las peticiones previas (OPTIONS preflight) se resuelvan correctamente.
            app.UseCors(); 

            app.UseRouting();

            // Autenticación (¿Quién eres?) siempre va antes de Autorización (¿Qué permisos tienes?)
            app.UseAuthentication(); 
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                // Mapear automáticamente los controladores decorados con [ApiController] a sus rutas correspondientes
                endpoints.MapControllers();
            });
        }
    }
}

