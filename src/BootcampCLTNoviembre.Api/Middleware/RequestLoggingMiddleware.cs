using System.Diagnostics;
using Serilog.Context;

namespace BootcampCLTNoviembre.Api.Middleware;

/// <summary>
/// Middleware centralizado de logging HTTP: UNA linea estructurada por request (en vez de logs sueltos por endpoint).
/// - Propaga/genera el CorrelationId (header X-Correlation-Id) y lo adjunta a TODOS los logs del request.
/// - Nivel segun el resultado: 1xx-3xx Information, 4xx Warning, 5xx Error (o excepcion no controlada).
/// - Debug para el inicio del request y para rutas de documentacion (/scalar, /openapi).
/// Debe registrarse ANTES de UseExceptionHandler para observar el status final ya traducido a ProblemDetails.
/// No registra cuerpos de request/response (evita datos sensibles).
/// </summary>
public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public const string CorrelationIdHeader = "X-Correlation-Id";

    /// <summary>Clave en HttpContext.Items donde el GlobalExceptionHandler deja el motivo del fallo.</summary>
    public const string ErrorItemKey = "Request.ErrorSummary";

    private static readonly string[] QuietPaths = ["/scalar", "/openapi"];

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context);
        context.Response.Headers[CorrelationIdHeader] = correlationId;

        var request = context.Request;
        var quiet = QuietPaths.Any(p => request.Path.StartsWithSegments(p));

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("RequestHost", request.Host.Value))
        using (LogContext.PushProperty("ClientIp", context.Connection.RemoteIpAddress?.ToString()))
        using (LogContext.PushProperty("UserAgent", request.Headers.UserAgent.ToString()))
        {
            logger.LogDebug("Inicio {RequestMethod} {RequestPath}", request.Method, request.Path.Value);

            var start = Stopwatch.GetTimestamp();
            try
            {
                await next(context);
            }
            catch (Exception ex)
            {
                // Solo llega aqui si el manejador de excepciones tambien fallo.
                logger.LogError(ex, "HTTP {RequestMethod} {RequestPath} fallo sin respuesta controlada en {ElapsedMs:0.0} ms",
                    request.Method, request.Path.Value, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                throw;
            }

            var status = context.Response.StatusCode;
            var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var endpoint = context.GetEndpoint()?.DisplayName;
            var errorSummary = context.Items.TryGetValue(ErrorItemKey, out var e) ? e as string : null;

            var level = status switch
            {
                >= 500 => LogLevel.Error,
                >= 400 => LogLevel.Warning,
                _ => quiet ? LogLevel.Debug : LogLevel.Information
            };

            using (LogContext.PushProperty("Endpoint", endpoint))
            {
                logger.Log(level,
                    "HTTP {RequestMethod} {RequestPath} respondio {StatusCode} en {ElapsedMs:0.0} ms {ErrorSummary}",
                    request.Method, request.Path.Value, status, elapsedMs, errorSummary ?? string.Empty);
            }
        }
    }

    private static string ResolveCorrelationId(HttpContext context)
    {
        var incoming = context.Request.Headers[CorrelationIdHeader].ToString();
        // Se acepta el del cliente solo si es razonable (evita inyectar valores enormes en los logs).
        return !string.IsNullOrWhiteSpace(incoming) && incoming.Length <= 64
            ? incoming
            : Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
    }
}
