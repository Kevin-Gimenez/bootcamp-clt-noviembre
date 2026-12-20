using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using BootcampCLTNoviembre.Application.Common;
using BootcampCLTNoviembre.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using BootcampCLTNoviembre.Api.Middleware;

namespace BootcampCLTNoviembre.Api.ExceptionHandling;

/// <summary>
/// Traduce excepciones a ProblemDetails (RFC 9457):
/// ValidationException -> 400, DomainException -> 400, NotFoundException -> 404,
/// falla de conexion a PostgreSQL -> 503, resto -> 500 sin detalle.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        ProblemDetails problem = exception switch
        {
            ValidationException ve => new HttpValidationProblemDetails(
                ve.Errors.GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Datos de entrada invalidos"
            },
            BadHttpRequestException bad => new ProblemDetails
            {
                Status = bad.StatusCode, Title = "Solicitud invalida", Detail = bad.Message
            },
            NotFoundException => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound, Title = "Recurso no encontrado", Detail = exception.Message
            },
            DomainException => new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest, Title = "Solicitud invalida", Detail = exception.Message
            },
            // Violacion del indice unico (carrera entre dos requests con el mismo nombre): es dato invalido, no error interno.
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Solicitud invalida",
                    Detail = "Ya existe un producto con ese nombre."
                },
            // PostgreSQL caido o inalcanzable (tambien cuando se agotan los reintentos de EnableRetryOnFailure).
            _ when EsFallaDeConexion(exception) => new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable, Title = "Base de datos no disponible"
            },
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError, Title = "Error interno"
            }
        };

        if (problem.Status >= StatusCodes.Status500InternalServerError)
        {
            // Unico lugar donde se registra el stack trace; el middleware agrega la linea resumen del request (Error).
            logger.LogError(exception, "{ErrorTitle}: {ExceptionType}", problem.Title, exception.GetType().Name);
        }
        else
        {
            // 4xx: no es un fallo del sistema. El middleware lo registra como Warning con este resumen (sin stack trace).
            context.Items[RequestLoggingMiddleware.ErrorItemKey] = $"| {problem.Title}: {Resumen(exception, problem)}";
            logger.LogWarning("Excepcion {ExceptionType} traducida a {StatusCode}", exception.GetType().Name, problem.Status);
        }

        context.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = problem
        });
    }

    private static string Resumen(Exception exception, ProblemDetails problem) => exception switch
    {
        ValidationException ve => string.Join("; ", ve.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}")),
        _ => problem.Detail ?? exception.Message
    };

    private static bool EsFallaDeConexion(Exception exception)
    {
        for (var ex = exception; ex is not null; ex = ex.InnerException)
        {
            // PostgresException = el servidor respondio con un error SQL (no es falla de conexion).
            if (ex is NpgsqlException and not PostgresException)
                return true;
        }
        return false;
    }
}
