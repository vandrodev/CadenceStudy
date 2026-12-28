using System.Text.Json;
using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Features.Admin;

public static class AdminAuditWriter
{
    public static AdminAuditLog Create(
        Guid adminUserId,
        string action,
        string targetType,
        string targetId,
        object details,
        DateTimeOffset now)
    {
        var json = JsonSerializer.Serialize(details);
        if (json.Length > AdminAuditLog.MaxDetailsJsonLength)
        {
            json = json[..AdminAuditLog.MaxDetailsJsonLength];
        }

        return new AdminAuditLog
        {
            Id = Guid.NewGuid(),
            AdminUserId = adminUserId,
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            DetailsJson = json,
            CreatedAt = now
        };
    }
}
