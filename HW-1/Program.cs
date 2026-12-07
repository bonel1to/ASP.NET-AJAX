using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Todo Management API",
        Version = "v1",
        Description = "API для управления задачами. Поддерживает фильтрацию и создание.",
        Contact = new OpenApiContact
        {
            Name = "API Support",
            Email = "support@example.com"
        },
        License = new OpenApiLicense
        {
            Name = "MIT",
            Url = new Uri("https://opensource.org/licenses/MIT")
        }
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Todo Management API v1"));

var todos = new ConcurrentDictionary<int, TodoItem>();
var lastId = 0;
var routes = app.MapGroup("/todos").WithTags("Todos");

routes.MapGet("", (bool? completed) =>
{
    var items = todos.Values
        .Where(todo => completed is null || todo.Completed == completed)
        .OrderBy(todo => todo.Id)
        .ToArray();

    return TypedResults.Ok(items);
}).WithSummary("Получить список задач с фильтром по статусу");

routes.MapGet("/{id:int}", Results<Ok<TodoItem>, NotFound> (int id) =>
{
    if (!todos.TryGetValue(id, out var item))
        return TypedResults.NotFound();

    return TypedResults.Ok(item);
}).WithName("GetTodoById")
    .WithSummary("Получить задачу по идентификатору");

routes.MapPost("", Results<CreatedAtRoute<TodoItem>, ValidationProblem> (CreateTodoRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Title))
    {
        return TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["title"] = ["Укажите название задачи."]
        });
    }

    var id = Interlocked.Increment(ref lastId);
    var item = new TodoItem(id, request.Title.Trim(), request.Completed);
    todos[id] = item;

    return TypedResults.CreatedAtRoute(item, "GetTodoById", new { id });
}).WithSummary("Создать задачу");

app.Run();

record TodoItem(int Id, string Title, bool Completed);
record CreateTodoRequest(string? Title, bool Completed = false);
