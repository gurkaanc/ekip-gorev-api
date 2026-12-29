using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EkipGorev.Tests;

/// <summary>API'yi gerçek bir SQLite dosyasıyla uçtan uca dener.</summary>
public sealed class ApiTests : IDisposable
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"ekipgorev-{Guid.NewGuid():N}.db");
    private readonly WebApplicationFactory<Program> _factory;

    public ApiTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={_databasePath}"));
    }

    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    [Fact]
    public async Task Request_without_known_user_is_rejected()
    {
        var anonymous = await _factory.CreateClient().GetAsync("/api/tasks");
        var unknown = await ClientFor(99).GetAsync("/api/tasks");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }

    [Fact]
    public async Task Status_flow_returns_expected_codes_and_keeps_history()
    {
        var mehmet = ClientFor(2);
        var id = await CreateTaskAsync(mehmet, assigneeId: 2);

        var skip = await SetStatusAsync(mehmet, id, "Done");
        var foreign = await SetStatusAsync(ClientFor(3), id, "InProgress");
        var start = await SetStatusAsync(mehmet, id, "InProgress");

        Assert.Equal(HttpStatusCode.Conflict, skip.StatusCode);
        Assert.Equal("invalid_status_transition", await ErrorCodeAsync(skip));
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);

        var history = await mehmet.GetFromJsonAsync<JsonElement>($"/api/tasks/{id}/history");
        Assert.Equal(1, history.GetArrayLength());
        Assert.Equal("Mehmet", history[0].GetProperty("changedBy").GetString());
    }

    [Fact]
    public async Task Concurrent_starts_cannot_exceed_limit()
    {
        var mehmet = ClientFor(2);
        var ayse = ClientFor(1);
        for (var i = 0; i < 2; i++)
        {
            var active = await CreateTaskAsync(mehmet, assigneeId: 2);
            (await SetStatusAsync(mehmet, active, "InProgress")).EnsureSuccessStatusCode();
        }

        var a = await CreateTaskAsync(mehmet, assigneeId: 2);
        var b = await CreateTaskAsync(mehmet, assigneeId: 2);

        var responses = await Task.WhenAll(
            Task.Run(() => SetStatusAsync(mehmet, a, "InProgress")),
            Task.Run(() => SetStatusAsync(ayse, b, "InProgress")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Workload_report_includes_users_without_tasks()
    {
        var ayse = ClientFor(1);
        var id = await CreateTaskAsync(ayse, assigneeId: 2, dueDate: "2020-01-01");
        (await SetStatusAsync(ayse, id, "InProgress")).EnsureSuccessStatusCode();
        await CreateTaskAsync(ayse, assigneeId: 2, dueDate: "2999-01-01");

        var report = await ayse.GetFromJsonAsync<JsonElement>("/api/reports/workload");

        Assert.Equal(4, report.GetArrayLength());
        var mehmet = report[1];
        Assert.Equal(2, mehmet.GetProperty("openTaskCount").GetInt32());
        Assert.Equal(1, mehmet.GetProperty("overdueTaskCount").GetInt32());
        var can = report[3];
        Assert.Equal(0, can.GetProperty("openTaskCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, can.GetProperty("averageCompletionHours").ValueKind);
    }

    private HttpClient ClientFor(int userId)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", userId.ToString());
        return client;
    }

    private static async Task<int> CreateTaskAsync(HttpClient client, int assigneeId, string dueDate = "2999-01-01")
    {
        var response = await client.PostAsJsonAsync("/api/tasks",
            new { title = "Deneme", assigneeId, priority = "Medium", dueDate });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetInt32();
    }

    private static Task<HttpResponseMessage> SetStatusAsync(HttpClient client, int id, string status) =>
        client.PutAsJsonAsync($"/api/tasks/{id}/status", new { status });

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("code").GetString();
    }
}
