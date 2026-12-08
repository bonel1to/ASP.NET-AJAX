using Microsoft.EntityFrameworkCore;

internal sealed class TodoDbContext(DbContextOptions<TodoDbContext> options) : DbContext(options)
{
    public DbSet<TodoItem> Todos => Set<TodoItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<TodoItem>().Property(todo => todo.Revision).IsConcurrencyToken();
}

internal sealed class TodoItem
{
    public int Id { get; init; }
    public required string Title { get; init; }
    public bool Completed { get; init; }
    public required string Revision { get; init; }

    public TodoResponse ToResponse() => new(Id, Title, Completed);
}

internal sealed record TodoResponse(int Id, string Title, bool Completed);
