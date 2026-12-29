using System.Text.Json.Serialization;
using EkipGorev.Api.Data;
using EkipGorev.Api.Infrastructure;
using EkipGorev.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseSqlite(services.GetRequiredService<IConfiguration>().GetConnectionString("Default")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<TaskService>();
builder.Services.AddScoped<ReportService>();

builder.Services
    .AddControllers()
    // Enum'lar JSON'da adlarıyla yazılır; sayı gönderilirse reddedilir.
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false)))
    // Doğrulama hataları da diğer hatalarla aynı biçimde dönsün.
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = context =>
    {
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Geçersiz istek",
            Detail = "Gönderilen alanları kontrol edin."
        };
        problem.Extensions["code"] = "validation_error";
        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    });

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions.TryAdd("code", $"http_{context.ProblemDetails.Status}"));
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    // Swagger sayfasındaki "Authorize" düğmesi X-User-Id başlığını ekler.
    o.AddSecurityDefinition("UserId", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = CurrentUserMiddleware.HeaderName,
        Description = "Kullanıcı Id: 1 Ayşe (Yönetici), 2 Mehmet, 3 Zeynep, 4 Can"
    });
    o.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("UserId", document)] = []
    });
});

var app = builder.Build();

// Veritabanı yoksa şema ve dört kullanıcı ile birlikte oluşturulur.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
}

// Örnek veri komutu: dotnet run -- seed 10000
if (args is ["seed", ..])
{
    var count = args.Length > 1 && int.TryParse(args[1], out var parsed) ? parsed : 10_000;
    using var scope = app.Services.CreateScope();
    await SampleData.SeedAndMeasureAsync(scope.ServiceProvider, count);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSwagger();
app.UseSwaggerUI();
app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/api"),
    api => api.UseMiddleware<CurrentUserMiddleware>());
app.MapControllers();

app.Run();
