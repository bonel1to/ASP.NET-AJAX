namespace AuthDemo.Security;

internal static class AuthPolicy
{
    public const string Automatic = "CookieOrBearer";
    public const string Web = "Web";
    public const string WebAdmin = "WebAdmin";
    public const string Api = "Api";
    public const string ApiAdmin = "ApiAdmin";
    public const string AdminRole = "admin";
    public const string SessionClaim = "sid";
}
