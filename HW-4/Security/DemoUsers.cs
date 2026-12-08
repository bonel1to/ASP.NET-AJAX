using Microsoft.AspNetCore.Identity;

namespace AuthDemo.Security;

public sealed record DemoUser(string Name, IReadOnlyList<string> Roles);

public sealed class DemoUsers
{
    private readonly PasswordHasher<DemoUser> hasher = new();
    private readonly Dictionary<string, (DemoUser User, string PasswordHash)> users =
        new(StringComparer.OrdinalIgnoreCase);

    public DemoUsers(IWebHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            Add(new DemoUser("alice", ["user", AuthPolicy.AdminRole]));
            Add(new DemoUser("bob", ["user"]));
        }
    }

    public DemoUser? Verify(string? username, string? password)
    {
        if (username is null || password is not { Length: > 0 and <= 256 })
            return null;

        if (!users.TryGetValue(username.Trim(), out var account))
            return null;

        var result = hasher.VerifyHashedPassword(account.User, account.PasswordHash, password);
        return result == PasswordVerificationResult.Failed ? null : account.User;
    }

    public DemoUser? Find(string username) =>
        users.TryGetValue(username, out var account) ? account.User : null;

    private void Add(DemoUser user) => users.Add(user.Name, (user, hasher.HashPassword(user, "p@ss")));
}
