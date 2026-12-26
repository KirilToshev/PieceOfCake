using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PieceOfCake.WebApi.Tests;

public class SleepingDatabaseTests
{
    /// <summary>
    /// Azure restarts the app when it takes too long to start, and the free database needs a minute to wake up.
    /// </summary>
    [Fact]
    public async Task App_Should_Start_Without_The_Database ()
    {
        // Takes connections but never answers.
        using var database = new TcpListener(IPAddress.Loopback, 0);
        database.Start();
        var port = ((IPEndPoint)database.LocalEndpoint).Port;

        await using var api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseSetting(
            "ConnectionStrings:SqlDatabase", $"Server=127.0.0.1,{port};User Id=sa;Password=none;Connect Timeout=1"));
        var response = await api.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(database.Pending(), "The app connected to the database while it started.");
    }
}
