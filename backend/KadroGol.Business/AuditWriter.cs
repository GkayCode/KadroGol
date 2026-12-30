namespace KadroGol.Api;

internal static class AuditWriter
{
    internal static Task Audit(AppDbContext db, int actor, string action, string type, string id)
    {
        db.AuditLogs.Add(new AuditLog { ActorId = actor, Action = action, EntityType = type, EntityId = id });
        return db.SaveChangesAsync();
    }
}
