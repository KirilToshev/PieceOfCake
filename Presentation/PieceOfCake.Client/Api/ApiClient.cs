using System.Net;
using System.Text.Json;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Localization;
using PieceOfCake.Client.Texts;

namespace PieceOfCake.Client.Api;

/// <summary>
/// Calls the Web API. What goes wrong comes back as an <see cref="ApiError"/>, with a text for the user.
/// </summary>
public class ApiClient(HttpClient http, IStringLocalizer<AppTexts> texts)
{
    /// <summary>
    /// The API doesn't know the user, because nobody is signed in or the login has expired.
    /// </summary>
    public event Action? LoginRefused;

    /// <summary>
    /// The full address of a page of the web app, for sharing it. The API and the web app are at the same address.
    /// </summary>
    public string GetPageAddress(string page) => new Uri(http.BaseAddress!, page).ToString();

    public Task<Result<T, ApiError>> GetAsync<T>(string url, CancellationToken cancellationToken = default) =>
        SendAsync<T>(HttpMethod.Get, url, body: null, cancellationToken);

    public async Task<UnitResult<ApiError>> PostAsync(string url, object? body = null, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body ?? new { }) };
        return await SendAsync(request, _ => Task.FromResult(true), cancellationToken);
    }

    /// <returns>What the API made of it, for example with the id it got.</returns>
    public Task<Result<T, ApiError>> PostAsync<T>(string url, object body, CancellationToken cancellationToken = default) =>
        SendAsync<T>(HttpMethod.Post, url, body, cancellationToken);

    public Task<Result<T, ApiError>> PutAsync<T>(string url, object body, CancellationToken cancellationToken = default) =>
        SendAsync<T>(HttpMethod.Put, url, body, cancellationToken);

    public async Task<UnitResult<ApiError>> PutAsync(string url, object body, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) };
        return await SendAsync(request, _ => Task.FromResult(true), cancellationToken);
    }

    public async Task<UnitResult<ApiError>> DeleteAsync(string url, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        return await SendAsync(request, _ => Task.FromResult(true), cancellationToken);
    }

    /// <returns>What is left, when the address isn't an item itself but something that belongs to one.</returns>
    public Task<Result<T, ApiError>> DeleteAsync<T>(string url, CancellationToken cancellationToken = default) =>
        SendAsync<T>(HttpMethod.Delete, url, body: null, cancellationToken);

    private async Task<Result<T, ApiError>> SendAsync<T>(HttpMethod method, string url, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
        return await SendAsync(request, async response =>
            (await response.Content.ReadFromJsonAsync<T>(cancellationToken))!, cancellationToken);
    }

    private async Task<Result<T, ApiError>> SendAsync<T>(
        HttpRequestMessage request, Func<HttpResponseMessage, Task<T>> read, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
                return await read(response);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                LoginRefused?.Invoke();
            return new ApiError(await ReadErrorAsync(response, cancellationToken), response.StatusCode);
        }
        // The second one is a time-out, unless the app itself stopped waiting.
        catch (Exception exception) when (exception is HttpRequestException
            || exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return new ApiError(texts["NoConnection"]);
        }
    }

    /// <summary>
    /// The API explains most errors, in the language of the user. Some have no text, such as an expired login.
    /// </summary>
    private async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<Problem>(cancellationToken);
            if (!string.IsNullOrEmpty(problem?.Detail))
                return problem.Detail;
        }
        catch (JsonException)
        {
            // Not an answer of the API itself, for example an error page of Azure.
        }

        return response.StatusCode == HttpStatusCode.Unauthorized ? texts["SignInFirst"] : texts["UnknownError"];
    }

    private record Problem(string? Detail);
}
