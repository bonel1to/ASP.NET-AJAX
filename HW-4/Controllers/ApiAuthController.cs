using AuthDemo.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AuthDemo.Controllers;

[ApiController]
[Route("api")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class ApiAuthController(DemoUsers users, SessionStore sessions, JwtTokens tokens) : ControllerBase
{
    [HttpPost("token")]
    public ActionResult<TokenResponse> Login(TokenRequest request)
    {
        var user = users.Verify(request.Username, request.Password);
        return user is null ? Unauthorized() : Ok(tokens.Issue(user));
    }

    [HttpPost("token/refresh")]
    public ActionResult<TokenResponse> Refresh(RefreshRequest request)
    {
        var username = sessions.RedeemRefreshToken(request.RefreshToken);
        var user = username is null ? null : users.Find(username);
        return user is null ? Unauthorized() : Ok(tokens.Issue(user));
    }

    [HttpGet("me")]
    [Authorize(Policy = AuthPolicy.Api)]
    public IActionResult Me() => Ok(new
    {
        username = User.Identity?.Name,
        roles = User.FindAll("role").Select(claim => claim.Value)
    });

    [HttpGet("admin")]
    [Authorize(Policy = AuthPolicy.ApiAdmin)]
    public IActionResult Admin() => Ok(new { message = "Доступ к API администратора разрешён." });
}

public sealed record TokenRequest(string? Username, string? Password);
public sealed record RefreshRequest(string? RefreshToken);
