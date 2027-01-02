using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PieceOfCake.WebApi.Tests;

public class SleepingDatabaseTests
{
    /// <summary>
    /// Its database takes connections but never answers.
    /// </summary>
    private static WebApplicationFactory<Program> NewApi(TcpListener database)
    {
        database.Start();
        var port = ((IPEndPoint)database.LocalEndpoint).Port;
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseSetting(
            "ConnectionStrings:SqlDatabase", $"Server=127.0.0.1,{port};User Id=sa;Password=none;Connect Timeout=1"));
    }

    /// <summary>
    /// Azure restarts the app when it takes too long to start, and the free database needs a minute to wake up.
    /// </summary>
    [Fact]
    public async Task App_Should_Start_Without_The_Database ()
    {
        using var database = new TcpListener(IPAddress.Loopback, 0);
        await using var api = NewApi(database);
        var response = await api.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(database.Pending(), "The app connected to the database while it started.");
    }

    /// <summary>
    /// People should see the web app at once, and not an empty page until the database is awake.
    /// </summary>
    [Fact]
    public async Task Web_App_Should_Open_Without_The_Database()
    {
        using var database = new TcpListener(IPAddress.Loopback, 0);
        await using var api = NewApi(database);
        var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/app.css")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/menus.js")).StatusCode);
        Assert.False(database.Pending(), "The web app needed the database.");
    }
}
