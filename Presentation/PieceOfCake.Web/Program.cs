using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using PieceOfCake.Client;
using PieceOfCake.Client.Accounts;
using PieceOfCake.Web.Accounts;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// The API is on the same address as the web app. The browser adds the login cookie and the language by itself.
builder.Services.AddSingleton(new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton<ILoginMethod, CookieLogin>();
builder.Services.AddSingleton<ILanguageSwitcher, BrowserLanguage>();
builder.Services.AddClient();

builder.Services.AddAuthorizationCore(options =>
{
    options.AddPolicy(Policies.CanEdit, policy => policy.RequireClaim(Policies.CanEdit));
    options.AddPolicy(Policies.CanReview, policy => policy.RequireClaim(Policies.CanReview));
    options.AddPolicy(Policies.ManageUsers, policy => policy.RequireRole(Session.AdminRole));
});
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddSingleton<AuthenticationStateProvider, SessionAuthenticationStateProvider>();

await builder.Build().RunAsync();
