using System.Net;
using System.Net.Http.Json;
using Booking.Api.Endpoints;

namespace Booking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class BookingFilterTests(ApiFixture api)
{
    [Fact]
    public async Task Bookings_can_be_filtered_by_status()
    {
        using var customer = await api.CustomerAsync();
        using var admin = await api.AdminAsync();
        var resource = await api.NewResourceAsync();
        var active = await BookAsync(customer, resource.Id, slotIndex: 0);
        var cancelled = await BookAsync(customer, resource.Id, slotIndex: 1);
        (await customer.PostAsync($"/api/bookings/{cancelled.Id}/cancel", null)).EnsureSuccessStatusCode();

        Assert.Equal(active.Id, Assert.Single(await ListAsync(customer, "/api/bookings?status=Active")).Id);
        Assert.Equal(cancelled.Id, Assert.Single(await ListAsync(customer, "/api/bookings?status=Cancelled")).Id);
        Assert.Equal(2, (await ListAsync(customer, "/api/bookings")).Count);

        var all = $"/api/bookings/all?resourceId={resource.Id}";
        Assert.Equal(active.Id, Assert.Single(await ListAsync(admin, $"{all}&status=Active")).Id);
    }

    [Fact]
    public async Task Unknown_status_is_rejected()
    {
        using var customer = await api.CustomerAsync();

        var response = await customer.GetAsync("/api/bookings?status=Unknown");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<ReservationResponse> BookAsync(HttpClient client, Guid resourceId, int slotIndex)
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
        var availability = await client.GetFromJsonAsync<AvailabilityResponse>(
            $"/api/resources/{resourceId}/availability?date={date:yyyy-MM-dd}");
        var slot = availability!.Slots[slotIndex];

        var response = await client.PostAsJsonAsync(
            "/api/bookings", new ReservationRequest(resourceId, slot.StartsAt, slot.EndsAt));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ReservationResponse>())!;
    }

    private static async Task<IReadOnlyList<ReservationResponse>> ListAsync(HttpClient client, string url) =>
        (await client.GetFromJsonAsync<PageResponse<ReservationResponse>>(url))!.Items;
}
