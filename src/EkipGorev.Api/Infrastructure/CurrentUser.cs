using EkipGorev.Api.Data;
using EkipGorev.Api.Domain;
using Microsoft.AspNetCore.Mvc;

namespace EkipGorev.Api.Infrastructure;

/// <summary>
/// Kullanıcıyı X-User-Id başlığından okur. Gerçek bir kimlik doğrulama değildir
/// (bkz. KARARLAR.md).
/// </summary>
public class CurrentUserMiddleware(RequestDelegate next, IProblemDetailsService problems)
{
    public const string HeaderName = "X-User-Id";

    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        User? user = null;
        if (int.TryParse(context.Request.Headers[HeaderName], out var id))
        {
            user = await db.Users.FindAsync([id], context.RequestAborted);
        }

        if (user is null)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Kullanıcı belirlenemedi",
                Detail = $"{HeaderName} başlığında geçerli bir kullanıcı Id'si gönderin."
            };
            problem.Extensions["code"] = "unknown_user";
            await problems.WriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem });
            return;
        }

        context.Items[typeof(User)] = user;
        await next(context);
    }
}

public static class CurrentUserExtensions
{
    public static User CurrentUser(this HttpContext context) => (User)context.Items[typeof(User)]!;
}
