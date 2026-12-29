using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Booking.Api.Endpoints;

namespace Booking.IntegrationTests;

[Collection(ApiCollection.Name)]
public class BookingTests(ApiFixture api)
{
    private static readonly DateOnly Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);

    [Fact]
    public async Task Booked_slot_disappears_from_availability_and_returns_after_cancelling()
    {
        using var customer = await api.CustomerAsync();
        var resource = await api.NewResourceAsync();
        var slot = (await SlotsAsync(customer, resource.Id))[0];
        Assert.True(slot.IsAvailable);

        var response = await BookAsync(customer, resource.Id, slot);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.False((await SlotsAsync(customer, resource.Id))[0].IsAvailable);

        var booking = (await response.Content.ReadFromJsonAsync<ReservationResponse>())!;
        var cancelled = await customer.PostAsync($"/api/bookings/{booking.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.True((await SlotsAsync(customer, resource.Id))[0].IsAvailable);

        // A cancelled booking stays in the table and must not block a new one.
        Assert.Equal(HttpStatusCode.Created, (await BookAsync(customer, resource.Id, slot)).StatusCode);
    }

    [Fact]
    public async Task Five_hundred_parallel_requests_for_one_slot_create_exactly_one_booking()
    {
        const int requests = 500;
        using var customer = await api.CustomerAsync();
        using var admin = await api.AdminAsync();
        var resource = await api.NewResourceAsync();
        var slot = (await SlotsAsync(customer, resource.Id))[0];

        var responses = await Task.WhenAll(
            Enumerable.Range(0, requests).Select(_ => BookAsync(customer, resource.Id, slot)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(requests - 1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var stored = await admin.GetFromJsonAsync<PageResponse<ReservationResponse>>(
            $"/api/bookings/all?resourceId={resource.Id}");
        Assert.Equal(1, stored!.Total);
    }

    [Fact]
    public async Task Parallel_requests_with_partly_overlapping_periods_never_overlap_in_the_database()
    {
        using var customer = await api.CustomerAsync();
        using var admin = await api.AdminAsync();
        var resource = await api.NewResourceAsync();
        var slots = await SlotsAsync(customer, resource.Id);

        // Two-hour bookings shifted by one hour: each one collides with both neighbours.
        var requests = Enumerable.Range(0, 140).Select(i => i % 7).Select(i => customer.PostAsJsonAsync(
            "/api/bookings", new ReservationRequest(resource.Id, slots[i].StartsAt, slots[i + 1].EndsAt)));
        var responses = await Task.WhenAll(requests);

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict));
        var stored = await admin.GetFromJsonAsync<PageResponse<ReservationResponse>>(
            $"/api/bookings/all?resourceId={resource.Id}&pageSize=100");
        var ordered = stored!.Items.OrderBy(b => b.StartsAt).ToList();
        Assert.True(ordered.Count > 0);
        Assert.All(ordered.Zip(ordered.Skip(1)), pair => Assert.True(pair.First.EndsAt <= pair.Second.StartsAt));
    }

    [Fact]
    public async Task Back_to_back_bookings_are_allowed()
    {
        using var customer = await api.CustomerAsync();
        var resource = await api.NewResourceAsync();
        var slots = await SlotsAsync(customer, resource.Id);

        Assert.Equal(HttpStatusCode.Created, (await BookAsync(customer, resource.Id, slots[0])).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await BookAsync(customer, resource.Id, slots[1])).StatusCode);
    }

    [Fact]
    public async Task Customer_cannot_see_or_cancel_someone_elses_booking()
    {
        using var owner = await api.CustomerAsync();
        using var stranger = await api.CustomerAsync();
        var resource = await api.NewResourceAsync();
        var response = await BookAsync(owner, resource.Id, (await SlotsAsync(owner, resource.Id))[0]);
        var booking = (await response.Content.ReadFromJsonAsync<ReservationResponse>())!;

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/bookings/{booking.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.PostAsync($"/api/bookings/{booking.Id}/cancel", null)).StatusCode);

        var list = await stranger.GetFromJsonAsync<PageResponse<ReservationResponse>>("/api/bookings");
        Assert.Equal(0, list!.Total);
    }

    [Fact]
    public async Task Admin_can_cancel_someone_elses_booking()
    {
        using var owner = await api.CustomerAsync();
        using var admin = await api.AdminAsync();
        var resource = await api.NewResourceAsync();
        var response = await BookAsync(owner, resource.Id, (await SlotsAsync(owner, resource.Id))[0]);
        var booking = (await response.Content.ReadFromJsonAsync<ReservationResponse>())!;

        var cancelled = await admin.PostAsync($"/api/bookings/{booking.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        // The owner sees the change too.
        var seenByOwner = await owner.GetFromJsonAsync<ReservationResponse>($"/api/bookings/{booking.Id}");
        Assert.Equal("Cancelled", seenByOwner!.Status);
    }

    [Fact]
    public async Task Broken_rule_gives_problem_details_with_a_code()
    {
        using var customer = await api.CustomerAsync();
        var resource = await api.NewResourceAsync();
        var slot = (await SlotsAsync(customer, resource.Id))[0];

        var response = await customer.PostAsJsonAsync(
            "/api/bookings", new ReservationRequest(resource.Id, slot.StartsAt, slot.EndsAt.AddMinutes(-15)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("not_on_slot_boundary", problem.GetProperty("code").GetString());
    }

    private static async Task<IReadOnlyList<SlotResponse>> SlotsAsync(HttpClient client, Guid resourceId) =>
        (await client.GetFromJsonAsync<AvailabilityResponse>(
            $"/api/resources/{resourceId}/availability?date={Date:yyyy-MM-dd}"))!.Slots;

    private static Task<HttpResponseMessage> BookAsync(HttpClient client, Guid resourceId, SlotResponse slot) =>
        client.PostAsJsonAsync("/api/bookings", new ReservationRequest(resourceId, slot.StartsAt, slot.EndsAt));
}
