# Booking Service

[Русская версия](README.ru.md)

An API and a small web page for booking anything with opening hours: meeting rooms, courts, studios.
Two people can never book the same time, even when their requests arrive at the same moment.

![Schedule with free, booked and own slots](docs/schedule.png)

**Stack:** .NET 10, ASP.NET Core Minimal APIs, EF Core, PostgreSQL, JWT, xUnit, Testcontainers, Docker, GitHub Actions

## Run it

You need Docker.

```bash
cp .env.example .env
docker compose up --build
```

Open <http://localhost:8080>. Create an account there, or sign in as the demo admin: `admin@example.com` / `Admin-demo-1`.
The OpenAPI document is at <http://localhost:8080/openapi/v1.json>, sample requests are in [requests.http](requests.http).

To debug the API from an IDE, start only the database with `docker compose up database`, then `dotnet run --project src/Booking.Api`.

## Tests

```bash
dotnet test
```

- **Unit tests** cover booking rules, slot overlap and daylight saving time.
- **Integration tests** run the real API against a real PostgreSQL in Docker. One of them sends 500 parallel requests for the same slot and expects one `201 Created` and 499 `409 Conflict`.

## How double booking is prevented

Checking for a free slot and then inserting is not enough: two requests can both see the slot as free. The final decision belongs to a PostgreSQL exclusion constraint:

```sql
EXCLUDE USING gist (
    resource_id WITH =,
    tstzrange(starts_at, ends_at, '[)') WITH &&
)
WHERE (status = 'Active')
```

- It rejects any overlap, not only identical start times, which a unique index could not do.
- `[)` excludes the end, so 10:00-11:00 and 11:00-12:00 don't collide.
- Cancelled bookings stay in the table as history and don't block the slot.
- It works with any number of API instances, unlike a lock in application memory.

The service still checks availability before inserting. That gives most requests a quick answer, but correctness doesn't depend on it.

## Structure

```mermaid
flowchart LR
    Web[Web page] --> Api
    Api[Booking.Api<br/>endpoints, services, auth] --> Infrastructure[Booking.Infrastructure<br/>EF Core, migrations]
    Api --> Domain[Booking.Domain<br/>entities and rules]
    Infrastructure --> Domain
    Infrastructure --> Db[(PostgreSQL)]
```

`Booking.Domain` has no dependencies, so its rules are tested without a database or a web server.

## Other decisions

| Decision | Why |
|---|---|
| Opening hours are local, bookings are stored in UTC | "Opens at 9:00" stays true when the clocks change |
| Someone else's booking returns 404, not 403 | The response doesn't confirm that the id exists |
| Business errors are `ProblemDetails` with a `code` | Clients can react to `slot_taken` without parsing text |
| No repository layer over EF Core | `DbContext` already is a unit of work, and the queries are simple |
| Migrations run at startup | Convenient for a demo. With several instances they belong in a separate deployment step |

## API

| Method and path | Access | Purpose |
|---|---|---|
| `POST /api/auth/register`, `/login` | Everyone | Get an access token |
| `GET /api/resources`, `/{id}` | Everyone | Resources |
| `GET /api/resources/{id}/availability?date=` | Everyone | Slots for a day |
| `POST /api/resources`, `PUT /{id}` | Admin | Manage resources |
| `POST /api/bookings` | Signed in | Book |
| `GET /api/bookings?status=`, `/{id}` | Signed in | Own bookings, optionally only `Active` or `Cancelled` |
| `POST /api/bookings/{id}/cancel` | Owner, admin | Cancel |
| `GET /api/bookings/all?resourceId=&status=` | Admin | All bookings |

## Known limits

- There are no refresh tokens: after an hour the user signs in again.
- Email addresses are not verified.
- Changing a resource's opening hours doesn't affect bookings that already exist.

## License

[MIT](LICENSE)
