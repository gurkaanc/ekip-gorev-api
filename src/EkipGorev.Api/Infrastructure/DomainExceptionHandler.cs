using EkipGorev.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace EkipGorev.Api.Infrastructure;

/// <summary>İş kuralı hatalarını tek yerde HTTP cevabına çevirir.</summary>
public class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException error)
        {
            return false;
        }

        var (status, title) = error.Kind switch
        {
            ErrorKind.Invalid => (StatusCodes.Status400BadRequest, "Geçersiz istek"),
            ErrorKind.Forbidden => (StatusCodes.Status403Forbidden, "Yetkiniz yok"),
            ErrorKind.NotFound => (StatusCodes.Status404NotFound, "Bulunamadı"),
            _ => (StatusCodes.Status409Conflict, "İş kuralı ihlali")
        };

        context.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Title = title, Detail = error.Message };
        problem.Extensions["code"] = error.Code;

        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem
        });
    }
}
