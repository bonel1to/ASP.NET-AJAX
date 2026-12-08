using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
var defaultConnection = new SqliteConnectionStringBuilder
{
    DataSource = Path.Combine(builder.Environment.ContentRootPath, "todos.db")
};
builder.Services.AddDbContext<TodoDbContext>(options => options.UseSqlite(
    builder.Configuration.GetConnectionString("Todos") ?? defaultConnection.ToString()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "Todo Management API",
    Version = "v1",
    Description = "Список задач, создание и обновление с проверкой ETag.",
    Contact = new OpenApiContact { Name = "API Support", Email = "support@example.com" },
    License = new OpenApiLicense { Name = "MIT", Url = new Uri("https://opensource.org/licenses/MIT") }
}));

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TodoDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.UseSwagger();
app.UseSwaggerUI(options =>
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Todo Management API v1"));

var routes = app.MapGroup("/todos").WithTags("Todos");

routes.MapGet("", async (bool? completed, TodoDbContext db, CancellationToken ct) =>
{
    var query = db.Todos.AsNoTracking();
    if (completed is bool status)
        query = query.Where(todo => todo.Completed == status);

    var items = await query.OrderBy(todo => todo.Id)
        .Select(todo => new TodoResponse(todo.Id, todo.Title, todo.Completed))
        .ToArrayAsync(ct);
    return TypedResults.Ok(items);
}).WithSummary("Получить список задач с фильтром по статусу");

routes.MapGet("/{id:int}", ReadTodo)
    .WithName("GetTodoById")
    .WithSummary("Получить задачу или подтвердить ETag из кеша")
    .Produces<TodoResponse>()
    .Produces(StatusCodes.Status304NotModified)
    .Produces(StatusCodes.Status404NotFound);

routes.MapMethods("/{id:int}", [HttpMethods.Head], ReadTodo).ExcludeFromDescription();

routes.MapPost("", async Task<IResult> (
    TodoRequest request, HttpResponse response, TodoDbContext db, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Title))
        return TitleRequired();

    var todo = new TodoItem
    {
        Title = request.Title.Trim(),
        Completed = request.Completed,
        Revision = NewRevision()
    };
    db.Todos.Add(todo);
    await db.SaveChangesAsync(ct);

    response.GetTypedHeaders().ETag = GetTag(todo.Revision);
    return TypedResults.CreatedAtRoute(todo.ToResponse(), "GetTodoById", new { id = todo.Id });
}).WithSummary("Создать задачу").Produces<TodoResponse>(StatusCodes.Status201Created);

routes.MapPut("/{id:int}", async Task<IResult> (
    int id, TodoRequest request, HttpContext context, TodoDbContext db, CancellationToken ct) =>
{
    var header = context.Request.Headers.IfMatch;
    if (header.Count == 0)
    {
        return Results.Problem(statusCode: StatusCodes.Status428PreconditionRequired,
            detail: "Передайте ETag задачи в заголовке If-Match.");
    }

    if (!TryReadTags(header, out var tags))
        return Results.BadRequest(new { error = "Некорректный заголовок If-Match." });

    if (string.IsNullOrWhiteSpace(request.Title))
        return TitleRequired();

    var title = request.Title.Trim();
    var nextRevision = NewRevision();
    var query = db.Todos.Where(todo => todo.Id == id);
    if (!tags.Contains(EntityTagHeaderValue.Any))
    {
        var accepted = tags.Where(tag => !tag.IsWeak)
            .Select(tag => tag.Tag.ToString()[1..^1])
            .ToArray();
        query = query.Where(todo => accepted.Contains(todo.Revision));
    }

    // Условие по версии проверяется тем же SQL-запросом, который обновляет задачу.
    var affected = await query.ExecuteUpdateAsync(update => update
        .SetProperty(todo => todo.Title, title)
        .SetProperty(todo => todo.Completed, request.Completed)
        .SetProperty(todo => todo.Revision, nextRevision), ct);

    var responseHeaders = context.Response.GetTypedHeaders();
    if (affected == 1)
    {
        responseHeaders.ETag = GetTag(nextRevision);
        return TypedResults.Ok(new TodoResponse(id, title, request.Completed));
    }

    var current = await db.Todos.AsNoTracking().SingleOrDefaultAsync(todo => todo.Id == id, ct);
    if (current is null)
        return TypedResults.NotFound();

    responseHeaders.ETag = GetTag(current.Revision);
    return Results.Problem(statusCode: StatusCodes.Status412PreconditionFailed,
        detail: "Версия задачи изменилась. Получите актуальную задачу перед обновлением.");
}).WithSummary("Обновить задачу с If-Match")
    .Produces<TodoResponse>()
    .Produces(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status412PreconditionFailed)
    .ProducesProblem(StatusCodes.Status428PreconditionRequired);

app.Run();

static async Task<IResult> ReadTodo(int id, HttpContext context, TodoDbContext db, CancellationToken ct)
{
    var todo = await db.Todos.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
    if (todo is null)
        return TypedResults.NotFound();

    var header = context.Request.Headers.IfNoneMatch;
    IList<EntityTagHeaderValue> tags = [];
    if (header.Count > 0 && !TryReadTags(header, out tags))
        return Results.BadRequest(new { error = "Некорректный заголовок If-None-Match." });

    var etag = GetTag(todo.Revision);
    var responseHeaders = context.Response.GetTypedHeaders();
    responseHeaders.ETag = etag;
    responseHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };

    if (tags.Any(tag => tag.Equals(EntityTagHeaderValue.Any) || tag.Compare(etag, useStrongComparison: false)))
        return TypedResults.StatusCode(StatusCodes.Status304NotModified);

    return TypedResults.Ok(todo.ToResponse());
}

static bool TryReadTags(StringValues header, out IList<EntityTagHeaderValue> tags)
{
    var lines = header.Select(value => value ?? string.Empty).ToArray();
    if (EntityTagHeaderValue.TryParseStrictList(lines, out var parsed) && parsed.Count > 0 &&
        (parsed.Count == 1 || !parsed.Contains(EntityTagHeaderValue.Any)))
    {
        tags = parsed;
        return true;
    }

    tags = [];
    return false;
}

static string NewRevision() => Guid.NewGuid().ToString("N");

static EntityTagHeaderValue GetTag(string revision) => new($"\"{revision}\"");

static IResult TitleRequired() => TypedResults.ValidationProblem(new Dictionary<string, string[]>
{
    ["title"] = ["Укажите название задачи."]
});

internal sealed record TodoRequest(string? Title, bool Completed = false);
