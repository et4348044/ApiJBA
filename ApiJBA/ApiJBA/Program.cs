using Microsoft.AspNetCore.Hosting;
using ApiJBA;

/// <summary>
/// Punto de entrada principal de la aplicación.
/// Configura el Host web y delega la inicialización de servicios y middleware a la clase Startup.
/// </summary>
var builder = WebApplication.CreateBuilder(args);

// Inicializa la clase Startup pasando la configuración cargada desde appsettings.json y las variables de entorno
var startup = new Startup(builder.Configuration);

// Registra todos los servicios de la aplicación en el contenedor de Dependencias de .NET Core (Inyección de Dependencias)
startup.ConfigureServices(builder.Services);

// Construye la aplicación Web (Pipeline de peticiones HTTP)
var app = builder.Build();

// Configura los middlewares y la tubería de procesamiento HTTP (CORS, Rutas, Autenticación, Autorización, Swagger, etc.)
startup.Configure(app, app.Environment);

// Inicia el servidor web Kestrel a la escucha de peticiones entrantes
app.Run();

