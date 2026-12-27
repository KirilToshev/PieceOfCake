using System.Net;
using Azure;
using Azure.Security.KeyVault.Secrets;
using MailKit.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PieceOfCake.WebApi.Emails;
using Testcontainers.Mailpit;

namespace PieceOfCake.WebApi.Tests;

/// <summary>
/// Sends to a mail server that needs a user name and password, like the real one.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class EmailSenderTests(ApiFixture api) : IAsyncLifetime
{
    private const string UserName = "our-user-name";
    private const string Password = "our-password";

    private readonly MailpitContainer _mail = new MailpitBuilder(ApiFixture.MailImage)
        .WithEnvironment("MP_SMTP_AUTH", $"{UserName}:{Password}")
        // The test has no certificate for an encrypted connection.
        .WithEnvironment("MP_SMTP_AUTH_ALLOW_INSECURE", "true")
        .Build();

    public Task InitializeAsync () => _mail.StartAsync();

    public Task DisposeAsync () => _mail.DisposeAsync().AsTask();

    private Task Send (SecretClient? keyVault)
    {
        var options = new EmailOptions { Host = _mail.Hostname, Port = _mail.SmtpPort, UseTls = false, From = "PieceOfCake <noreply@example.com>" };
        return new EmailSender(Options.Create(options), keyVault).SendAsync("anna@example.com", "Subject", "Text", CancellationToken.None);
    }

    [Fact]
    public async Task Should_Sign_In_With_The_Password_From_The_Key_Vault ()
    {
        var keyVault = new FakeKeyVault { [EmailSender.UserNameSecret] = UserName, [EmailSender.PasswordSecret] = "an old password" };
        await Assert.ThrowsAsync<AuthenticationException>(() => Send(keyVault));

        // Works at once, without a restart.
        keyVault[EmailSender.PasswordSecret] = Password;
        await Send(keyVault);

        // Without a Key Vault it doesn't sign in, and this server refuses that.
        await Assert.ThrowsAnyAsync<Exception>(() => Send(keyVault: null));
    }

    [Fact]
    public async Task App_Should_Start_Without_Reaching_The_Key_Vault ()
    {
        Assert.Null(api.Services.GetService<SecretClient>());

        await using var app = api.WithWebHostBuilder(builder => builder
            .UseSetting("Email:KeyVault", "https://does-not-exist.example/")
            .UseSetting("Email:KeyVaultClientId", Guid.NewGuid().ToString()));

        Assert.Equal(HttpStatusCode.OK, (await app.CreateClient().GetAsync("/health")).StatusCode);
        Assert.Equal("https://does-not-exist.example/", app.Services.GetRequiredService<SecretClient>().VaultUri.ToString());
    }

    private class FakeKeyVault : SecretClient
    {
        private readonly Dictionary<string, string> _values = [];

        public string this[string name] { set => _values[name] = value; }

        public override Task<Response<KeyVaultSecret>> GetSecretAsync (
            string name, string? version = null, SecretContentType? outContentType = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Response.FromValue(new KeyVaultSecret(name, _values[name]), null!));
    }
}
