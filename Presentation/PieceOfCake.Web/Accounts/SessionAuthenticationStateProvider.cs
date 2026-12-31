using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using PieceOfCake.Client.Accounts;

namespace PieceOfCake.Web.Accounts;

/// <summary>
/// Tells Blazor who is signed in, so [Authorize] works on pages. This only decides what people see:
/// the API checks every request again.
/// </summary>
public class SessionAuthenticationStateProvider : AuthenticationStateProvider
{
    private readonly Session _session;
    private Task? _loading;

    public SessionAuthenticationStateProvider(Session session)
    {
        _session = session;
        _session.Changed += () => NotifyAuthenticationStateChanged(Task.FromResult(Read()));
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        await (_loading ??= _session.LoadAsync());
        return Read();
    }

    private AuthenticationState Read()
    {
        if (_session.User is not { } user)
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));

        var claims = user.Roles.Select(x => new Claim(ClaimTypes.Role, x)).Append(new Claim(ClaimTypes.Name, user.DisplayName ?? user.Email));
        if (user.CanEdit)
            claims = claims.Append(new Claim(Policies.CanEdit, "true"));
        if (user.CanReview)
            claims = claims.Append(new Claim(Policies.CanReview, "true"));
        return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookie")));
    }
}
