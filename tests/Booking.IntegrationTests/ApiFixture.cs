using System.Net.Http.Headers;
using System.Net.Http.Json;
using Booking.Api.Endpoints;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Booking.IntegrationTests;

/// <summary>Runs the real API against a real PostgreSQL in Docker. Needs a running Docker engine.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "Admin-test-1";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder().WithImage("postgres:17").Build();
    private WebApplicationFactory<Program> _factory = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Testing");
            // Stays below the default PostgreSQL limit of 100 connections.
            host.UseSetting("ConnectionStrings:Database", $"{_postgres.GetConnectionString()};Maximum Pool Size=50");
            host.UseSetting("Jwt:Key", "integration-tests-key-0123456789-0123456789");
            host.UseSetting("Seed:AdminEmail", AdminEmail);
            host.UseSetting("Seed:AdminPassword", AdminPassword);
            host.UseSetting("RateLimit:AuthRequestsPerMinute", "10000");
        });
        _factory.CreateClient().Dispose(); // starts the API and applies migrations
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public HttpClient Anonymous() => _factory.CreateClient();

    public async Task<HttpClient> CustomerAsync()
    {
        var client = Anonymous();
        var request = new RegisterRequest($"{Guid.NewGuid():N}@test.local", "Customer-pass-1", "Test Customer");
        return await SignInAsync(client, await client.PostAsJsonAsync("/api/auth/register", request));
    }

    public async Task<HttpClient> AdminAsync()
    {
        var client = Anonymous();
        var request = new LoginRequest(AdminEmail, AdminPassword);
        return await SignInAsync(client, await client.PostAsJsonAsync("/api/auth/login", request));
    }

    /// <summary>Every test books its own resource, so tests don't affect each other.</summary>
    public async Task<ResourceResponse> NewResourceAsync()
    {
        using var admin = await AdminAsync();
        var response = await admin.PostAsJsonAsync("/api/resources", SampleResource());
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ResourceResponse>())!;
    }

    public static ResourceRequest SampleResource() =>
        new($"Room {Guid.NewGuid():N}", "For tests", 4, "Europe/Bratislava", new(9, 0), new(17, 0), 60);

    private static async Task<HttpClient> SignInAsync(HttpClient client, HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
