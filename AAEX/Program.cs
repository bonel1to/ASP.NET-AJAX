using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "Notes API",
    Version = "v1"
}));

builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        if (context.ProblemDetails.Status == StatusCodes.Status400BadRequest &&
            context.ProblemDetails is not HttpValidationProblemDetails)
        {
            context.ProblemDetails.Detail ??= "Проверьте формат JSON и параметры запроса.";
        }
    };
});

var app = builder.Build();

app.UseStatusCodePages();
app.UseSwagger();
app.UseSwaggerUI();
app.MapGet("/", () => TypedResults.Redirect("/swagger")).ExcludeFromDescription();

var notes = new Dictionary<Guid, Note>();
var sync = new object();
var routes = app.MapGroup("/notes").WithTags("Заметки");

routes.MapGet("", (bool? pinned) =>
{
    lock (sync)
    {
        var result = notes.Values
            .Where(note => pinned is null || note.IsPinned == pinned.Value)
            .ToArray();

        return TypedResults.Ok(result);
    }
}).WithSummary("Получить список заметок");

routes.MapGet("/{id}", Results<Ok<Note>, NotFound> (Guid id) =>
{
    lock (sync)
    {
        return notes.TryGetValue(id, out var note)
            ? TypedResults.Ok(note)
            : TypedResults.NotFound();
    }
}).WithName("GetNoteById")
    .WithSummary("Получить заметку по ID");

routes.MapPost("", Results<CreatedAtRoute<Note>, ValidationProblem> (NoteRequest request) =>
{
    var error = ValidateTitle(request.Title);
    if (error is not null)
        return error;

    var note = new Note(
        Guid.NewGuid(), request.Title!.Trim(), request.Content ?? string.Empty,
        DateTime.UtcNow, request.IsPinned);

    lock (sync)
    {
        notes.Add(note.Id, note);
    }

    return TypedResults.CreatedAtRoute(note, "GetNoteById", new { id = note.Id });
}).WithSummary("Создать заметку");

routes.MapPut("/{id}", Results<Ok<Note>, NotFound, ValidationProblem> (Guid id, NoteRequest request) =>
{
    var error = ValidateTitle(request.Title);
    if (error is not null)
        return error;

    lock (sync)
    {
        if (!notes.TryGetValue(id, out var note))
            return TypedResults.NotFound();

        var updated = note with
        {
            Title = request.Title!.Trim(),
            Content = request.Content ?? string.Empty,
            IsPinned = request.IsPinned
        };
        notes[id] = updated;
        return TypedResults.Ok(updated);
    }
}).WithSummary("Обновить заметку");

routes.MapDelete("/{id}", Results<NoContent, NotFound> (Guid id) =>
{
    lock (sync)
    {
        return notes.Remove(id) ? TypedResults.NoContent() : TypedResults.NotFound();
    }
}).WithSummary("Удалить заметку");

app.Run();

static ValidationProblem? ValidateTitle(string? title)
{
    string? message = null;
    if (string.IsNullOrWhiteSpace(title))
        message = "Укажите заголовок заметки.";
    else if (title.Length > NoteRequest.MaxTitleLength)
        message = $"Заголовок не должен быть длиннее {NoteRequest.MaxTitleLength} символов.";

    return message is null ? null : TypedResults.ValidationProblem(new Dictionary<string, string[]>
    {
        ["title"] = [message]
    });
}
