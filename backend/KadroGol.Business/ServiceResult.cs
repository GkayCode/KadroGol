namespace KadroGol.Api;

public enum Outcome { Success, Created, Empty, Invalid, Duplicate, Missing, Forbidden, Unauthenticated }

public sealed record ServiceResult(Outcome Outcome, object? Value = null, string? Location = null)
{
    public static ServiceResult Ok(object value) => new(Outcome.Success, value);
    public static ServiceResult Created(string location, object value) => new(Outcome.Created, value, location);
    public static ServiceResult NoContent() => new(Outcome.Empty);
    public static ServiceResult BadRequest(string message) => new(Outcome.Invalid, message);
    public static ServiceResult Conflict(string message) => new(Outcome.Duplicate, message);
    public static ServiceResult NotFound() => new(Outcome.Missing);
    public static ServiceResult Forbid() => new(Outcome.Forbidden);
    public static ServiceResult Unauthorized() => new(Outcome.Unauthenticated);
}
