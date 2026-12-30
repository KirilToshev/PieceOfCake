using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// What the web app needs of a browser to change the language: its cookies, and loading the page again.
/// </summary>
internal sealed class FakeBrowser : NavigationManager, IJSRuntime
{
    private readonly Dictionary<string, string> _cookies = new() { ["other"] = "1" };

    public FakeBrowser() => Initialize("http://localhost/", "http://localhost/dishes");

    public bool RefusesCookies { get; init; }

    public string Cookies => string.Join("; ", _cookies.Select(x => $"{x.Key}={x.Value}"));

    public int Reloads { get; private set; }

    public override void Refresh(bool forceReload = false)
    {
        Assert.True(forceReload);
        Reloads++;
    }

    public ValueTask<TValue> GetValueAsync<TValue>(string identifier)
    {
        Assert.Equal("document.cookie", identifier);
        return ValueTask.FromResult((TValue)(object)Cookies);
    }

    public ValueTask SetValueAsync<TValue>(string identifier, TValue value)
    {
        Assert.Equal("document.cookie", identifier);
        var parts = ((string)(object)value!).Split("; ");
        Assert.Contains("path=/", parts);
        if (RefusesCookies)
            return ValueTask.CompletedTask;

        var cookie = parts[0].Split('=', 2);
        if (parts.Contains("max-age=0"))
            _cookies.Remove(cookie[0]);
        else
            _cookies[cookie[0]] = cookie[1];
        return ValueTask.CompletedTask;
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        throw new NotSupportedException();
}
