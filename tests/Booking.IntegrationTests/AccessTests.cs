using System.Net;
using System.Net.Http.Json;
using Booking.Api.Endpoints;

namespace Booking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AccessTests(ApiFixture api)
{
    [Fact]
    public async Task Bookings_need_a_token()
    {
        using var client = api.Anonymous();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/bookings")).StatusCode);
    }

    [Fact]
    public async Task Forged_token_is_rejected()
    {
        using var client = await api.CustomerAsync();
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        var signatureStart = token.LastIndexOf('.') + 1;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token[..signatureStart] + new string('A', 43));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/bookings")).StatusCode);
    }

    [Fact]
    public async Task Customer_cannot_use_admin_endpoints()
    {
        using var customer = await api.CustomerAsync();

        var create = await customer.PostAsJsonAsync("/api/resources", ApiFixture.SampleResource());
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/bookings/all")).StatusCode);
    }

    [Fact]
    public async Task Email_is_unique_regardless_of_case()
    {
        using var client = api.Anonymous();
        var name = Guid.NewGuid().ToString("N");
        var first = await client.PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest($"{name}@test.local", "Customer-pass-1", "First"));
        var second = await client.PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest($"{name.ToUpperInvariant()}@TEST.local", "Customer-pass-1", "Second"));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_look_the_same()
    {
        using var client = api.Anonymous();
        var wrongPassword = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(ApiFixture.AdminEmail, "wrong-password"));
        var unknownEmail = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("nobody@test.local", "wrong-password"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
    }

    [Fact]
    public async Task Invalid_input_is_rejected()
    {
        using var client = api.Anonymous();

        var register = await client.PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest("not-an-email", "short", ""));
        Assert.Equal(HttpStatusCode.BadRequest, register.StatusCode);

        using var customer = await api.CustomerAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await customer.GetAsync("/api/bookings?pageSize=1000")).StatusCode);
    }
}
