using System.Text.Json.Serialization;
using BootcampCLTNoviembre.Api.Endpoints;
using BootcampCLTNoviembre.Api.ExceptionHandling;
using BootcampCLTNoviembre.Api.Logging;
using BootcampCLTNoviembre.Api.Middleware;
using BootcampCLTNoviembre.Application;
using BootcampCLTNoviembre.Application.Products;
using BootcampCLTNoviembre.Infrastructure;
using Scalar.AspNetCore;
using Serilog;

// Logger de arranque: captura (Fatal) los errores que ocurren antes de que el host exista.
Log.Logger = SerilogConfiguration.CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Serilog reemplaza al logging por defecto. Sinks asincronos: consola + Seq.
    builder.Host.UseSerilog((context, _, logger) =>
        SerilogConfiguration.Configure(logger, context.Configuration, context.HostingEnvironment));

    builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddOpenApi();
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    // Composition Root: Application (mediator, handlers, validadores) + Infrastructure (EF Core + PostgreSQL)
    var minimumStock = builder.Configuration.GetValue<int?>(
        $"{ProductSettings.SectionName}:{nameof(ProductSettings.MinimumStock)}")
        ?? ProductSettings.DefaultMinimumStock;

    builder.Services.AddApplication(new ProductSettings(minimumStock));
    builder.Services.AddInfrastructure(builder.Configuration);

    var app = builder.Build();

    // Orden importante: el logging envuelve al manejador de excepciones para ver el status final.
    app.UseMiddleware<RequestLoggingMiddleware>();
    app.UseExceptionHandler();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.MapScalarApiReference();
    }

    app.MapProductsEndpoints();

    Log.Information("Iniciando {Application} en entorno {Environment}",
        SerilogConfiguration.ApplicationName, app.Environment.EnvironmentName);
    app.Run();
    return 0;
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "La aplicacion termino inesperadamente durante el arranque");
    return 1;
}
finally
{
    // Vacia los buffers de los sinks asincronos (Seq) antes de salir.
    Log.CloseAndFlush();
}
