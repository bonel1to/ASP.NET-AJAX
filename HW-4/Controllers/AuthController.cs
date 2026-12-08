using System.Security.Claims;
using AuthDemo.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AuthDemo.Controllers;

[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class AuthController(DemoUsers users, SessionStore sessions) : Controller
{
    private const string Cookies = CookieAuthenticationDefaults.AuthenticationScheme;

    [HttpGet("/login")]
    public async Task<IActionResult> Login()
    {
        if ((await HttpContext.AuthenticateAsync(Cookies)).Succeeded)
            return RedirectToAction(nameof(Profile));

        return View(new LoginForm());
    }

    [HttpPost("/login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginForm form)
    {
        var user = users.Verify(form.Username, form.Password);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Неверный логин или пароль.");
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return View(form);
        }

        var previousSession = (await HttpContext.AuthenticateAsync(Cookies)).Principal;
        sessions.RevokeCookieSession(previousSession?.FindFirstValue(AuthPolicy.SessionClaim));

        var expires = DateTimeOffset.UtcNow.AddHours(form.RememberMe ? 168 : 8);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Name),
            new(ClaimTypes.Name, user.Name),
            new(AuthPolicy.SessionClaim, sessions.CreateCookieSession(expires))
        };
        claims.AddRange(user.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Cookies));
        await HttpContext.SignInAsync(Cookies, principal, new AuthenticationProperties
        {
            IsPersistent = form.RememberMe,
            ExpiresUtc = expires
        });

        return RedirectToAction(nameof(Profile));
    }

    [HttpGet("/profile")]
    [Authorize(Policy = AuthPolicy.Web)]
    public IActionResult Profile() => View();

    [HttpGet("/admin")]
    [Authorize(Policy = AuthPolicy.WebAdmin)]
    public IActionResult Admin() => View("Access", "У вас есть доступ к разделу администратора.");

    [HttpGet("/forbidden")]
    public IActionResult Forbidden()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("Access", "Для этого раздела нужна роль admin.");
    }

    [HttpPost("/logout")]
    [Authorize(Policy = AuthPolicy.Web)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        sessions.RevokeCookieSession(User.FindFirstValue(AuthPolicy.SessionClaim));
        await HttpContext.SignOutAsync(Cookies);
        return RedirectToAction(nameof(Login));
    }
}

public sealed class LoginForm
{
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool RememberMe { get; set; }
}
