using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Validation;

namespace ReminderEngine.Api.Endpoints;

public static class ItemEndpoints
{
    public static IEndpointRouteBuilder MapItemEndpoints(this IEndpointRouteBuilder app)
    {
        var items = app.MapGroup("/api/items").WithTags("Items");

        items.MapGet("/", ListAsync);
        items.MapGet("/{id:guid}", GetAsync).WithName("GetItem");
        items.MapPost("/", CreateAsync);

        return app;
    }

    private static async Task<Ok<List<ItemResponse>>> ListAsync(ReminderDbContext db, CancellationToken ct)
    {
        var items = await db.Items.AsNoTracking()
            .OrderBy(i => i.CreatedUtc).ThenBy(i => i.Id)
            .ToListAsync(ct);
        return TypedResults.Ok(items.ConvertAll(i => i.ToResponse()));
    }

    private static async Task<Results<Ok<ItemResponse>, NotFound>> GetAsync(Guid id, ReminderDbContext db, CancellationToken ct)
    {
        var item = await db.Items.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
        return item is null ? TypedResults.NotFound() : TypedResults.Ok(item.ToResponse());
    }

    private static async Task<Results<CreatedAtRoute<ItemResponse>, ValidationProblem>> CreateAsync(
        ItemRequest? request, ReminderDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var errors = ItemValidator.Validate(request);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var item = ItemValidator.ToEntity(request!, clock.GetUtcNow());
        db.Items.Add(item);
        await db.SaveChangesAsync(ct);

        return TypedResults.CreatedAtRoute(item.ToResponse(), "GetItem", new { id = item.Id });
    }
}
