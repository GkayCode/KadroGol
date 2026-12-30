using KadroGol.Api;

internal static class ApiHelpers
{
    internal static IResult ToHttp(this ServiceResult result) => result.Outcome switch
    {
        Outcome.Success => Results.Ok(result.Value),
        Outcome.Created => Results.Created(result.Location, result.Value),
        Outcome.Empty => Results.NoContent(),
        Outcome.Invalid => Results.BadRequest(new { success = false, message = result.Value }),
        Outcome.Duplicate => Results.Conflict(new { success = false, message = result.Value }),
        Outcome.Missing => Results.NotFound(),
        Outcome.Forbidden => Results.Forbid(),
        Outcome.Unauthenticated => Results.Unauthorized(),
        _ => throw new InvalidOperationException("Bilinmeyen işlem sonucu.")
    };
}
