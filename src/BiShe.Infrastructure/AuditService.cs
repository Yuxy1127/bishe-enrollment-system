using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;

namespace BiShe.Infrastructure;

public sealed class AuditService(AppDbContext db) : IAuditService
{
    public async Task<IReadOnlyList<AuditLogDto>> GetRecentAsync(string? keyword, CancellationToken ct = default)
    {
        var query = db.AuditLogs.AsNoTracking().Include(x => x.User).AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            query = query.Where(x =>
                x.Action.Contains(value) ||
                x.EntityType.Contains(value) ||
                x.Detail.Contains(value) ||
                (x.User != null && x.User.Name.Contains(value)));
        }
        var rows = await query.ToListAsync(ct);
        return rows.OrderByDescending(x => x.CreatedAt)
            .Take(200)
            .Select(x => new AuditLogDto(
                x.Id,
                x.User == null ? "系统" : x.User.Name,
                x.Action,
                x.EntityType,
                x.EntityId,
                x.Detail,
                x.IpAddress,
                x.CreatedAt))
            .ToList();
    }

    public async Task WriteAsync(
        Guid? userId,
        string action,
        string entityType,
        string? entityId,
        string detail,
        string? ipAddress,
        CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Detail = detail,
            IpAddress = ipAddress
        });
        await db.SaveChangesAsync(ct);
    }
}
