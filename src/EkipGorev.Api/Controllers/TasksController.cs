using System.ComponentModel.DataAnnotations;
using EkipGorev.Api.Contracts;
using EkipGorev.Api.Domain;
using EkipGorev.Api.Infrastructure;
using EkipGorev.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace EkipGorev.Api.Controllers;

[ApiController]
[Route("api/tasks")]
public class TasksController(TaskService tasks) : ControllerBase
{
    [HttpGet]
    public Task<PagedResponse<TaskListItem>> List(
        [FromQuery, EnumDataType(typeof(TaskState))] TaskState? status,
        [FromQuery] int? assigneeId,
        [FromQuery, Range(1, 1_000_000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken ct = default) =>
        tasks.ListAsync(status, assigneeId, page, pageSize, ct);

    [HttpGet("{id:int}")]
    public Task<TaskResponse> Get(int id, CancellationToken ct) => tasks.GetAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<TaskResponse>> Create(SaveTaskRequest request, CancellationToken ct)
    {
        var task = await tasks.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = task.Id }, task);
    }

    [HttpPut("{id:int}")]
    public Task<TaskResponse> Update(int id, SaveTaskRequest request, CancellationToken ct) =>
        tasks.UpdateAsync(id, request, ct);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await tasks.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/status")]
    public Task<TaskResponse> ChangeStatus(int id, ChangeStatusRequest request, CancellationToken ct) =>
        tasks.ChangeStatusAsync(id, request.Status!.Value, HttpContext.CurrentUser(), ct);

    [HttpGet("{id:int}/history")]
    public Task<List<StatusChangeResponse>> History(int id, CancellationToken ct) =>
        tasks.GetHistoryAsync(id, ct);

    [HttpPost("{id:int}/subtasks")]
    public async Task<ActionResult<SubTaskResponse>> AddSubTask(
        int id, CreateSubTaskRequest request, CancellationToken ct)
    {
        var subTask = await tasks.AddSubTaskAsync(id, request.Title!, ct);
        return CreatedAtAction(nameof(Get), new { id }, subTask);
    }

    [HttpPost("{id:int}/subtasks/{subTaskId:int}/complete")]
    public Task<SubTaskResponse> CompleteSubTask(int id, int subTaskId, CancellationToken ct) =>
        tasks.CompleteSubTaskAsync(id, subTaskId, ct);
}
