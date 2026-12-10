using System.Security.Cryptography;
using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;

namespace BiShe.Infrastructure;

public sealed class AccountService(AppDbContext db) : IAccountService
{
    public async Task<CurrentUserDto?> ValidateLoginAsync(string account, string password, CancellationToken ct = default)
    {
        var normalized = account.Trim();
        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Account == normalized && x.IsActive, ct);
        if (user is null || !PasswordHasher.Verify(password, user.PasswordHash))
        {
            return null;
        }

        return new CurrentUserDto(user.Id, user.Account, user.Name, user.Major);
    }

    public async Task<CurrentUserDto?> GetUserAsync(Guid userId, CancellationToken ct = default)
    {
        return await db.Users.AsNoTracking()
            .Where(x => x.Id == userId && x.IsActive)
            .Select(x => new CurrentUserDto(x.Id, x.Account, x.Name, x.Major))
            .SingleOrDefaultAsync(ct);
    }

    public async Task<ServiceResult> ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken ct = default)
    {
        if (newPassword.Length < 8)
        {
            return ServiceResult.Fail("新密码至少需要 8 个字符。");
        }

        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null || !PasswordHasher.Verify(currentPassword, user.PasswordHash))
        {
            return ServiceResult.Fail("当前密码不正确。");
        }

        user.PasswordHash = PasswordHasher.Hash(newPassword);
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = "修改密码",
            EntityType = "User",
            EntityId = userId.ToString(),
            Detail = $"{user.Name} 修改了登录密码。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("密码已更新，请使用新密码重新登录。");
    }

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(Guid userId, CancellationToken ct = default)
    {
        var codes = await db.UserRoles
            .Where(x => x.UserId == userId && x.User.IsActive)
            .SelectMany(x => x.Role.RolePermissions)
            .Select(x => x.Permission.Code)
            .Distinct()
            .ToListAsync(ct);
        return codes.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<UserSummaryDto>> GetUsersAsync(string? keyword, CancellationToken ct = default)
    {
        var query = db.Users.AsNoTracking()
            .Include(x => x.UserRoles)
            .ThenInclude(x => x.Role)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            query = query.Where(x =>
                x.Account.Contains(value) ||
                x.Name.Contains(value) ||
                (x.Email != null && x.Email.Contains(value)));
        }

        var users = await query.ToListAsync(ct);
        return users.OrderByDescending(x => x.CreatedAt).Select(x => new UserSummaryDto(
            x.Id,
            x.Account,
            x.Name,
            x.Email,
            x.Major,
            x.IsActive,
            x.CreatedAt,
            x.UserRoles.Select(role => role.Role.Name).OrderBy(name => name).ToList())).ToList();
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default)
    {
        return await db.Roles.AsNoTracking()
            .OrderByDescending(x => x.IsSystem)
            .ThenBy(x => x.Name)
            .Select(x => new RoleDto(
                x.Id,
                x.Code,
                x.Name,
                x.Description,
                x.IsSystem,
                x.UserRoles.Count,
                x.RolePermissions.Count))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PermissionDto>> GetPermissionsCatalogAsync(CancellationToken ct = default)
    {
        return await db.Permissions.AsNoTracking()
            .OrderBy(x => x.Group)
            .ThenBy(x => x.Name)
            .Select(x => new PermissionDto(x.Id, x.Code, x.Name, x.Group))
            .ToListAsync(ct);
    }

    public async Task<ServiceResult> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        var account = request.Account.Trim();
        var name = request.Name.Trim();
        if (account.Length < 3 || name.Length < 2)
        {
            return ServiceResult.Fail("账号至少 3 个字符，姓名至少 2 个字符。");
        }
        if (request.Password.Length < 8)
        {
            return ServiceResult.Fail("初始密码至少需要 8 个字符。");
        }
        if (await db.Users.AnyAsync(x => x.Account == account, ct))
        {
            return ServiceResult.Fail("该账号已存在。");
        }

        var roleIds = request.RoleIds.Distinct().ToList();
        var roles = await db.Roles.Where(x => roleIds.Contains(x.Id)).ToListAsync(ct);
        if (roles.Count != roleIds.Count || roles.Count == 0)
        {
            return ServiceResult.Fail("请至少选择一个有效角色。");
        }

        var user = new AppUser
        {
            Account = account,
            Name = name,
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Major = string.IsNullOrWhiteSpace(request.Major) ? null : request.Major.Trim(),
            PasswordHash = PasswordHasher.Hash(request.Password)
        };
        db.Users.Add(user);
        db.UserRoles.AddRange(roles.Select(role => new UserRole { User = user, Role = role }));
        db.AuditLogs.Add(new AuditLog
        {
            Action = "新增用户",
            EntityType = "User",
            EntityId = user.Id.ToString(),
            Detail = $"新增用户 {user.Name}（{user.Account}），分配角色：{string.Join("、", roles.Select(x => x.Name))}。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("用户已创建。");
    }

    public async Task<ServiceResult> SetUserActiveAsync(Guid userId, bool isActive, CancellationToken ct = default)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null)
        {
            return ServiceResult.Fail("用户不存在。");
        }
        if (!isActive)
        {
            var isLastAdmin = await IsLastActiveUserWithPermissionAsync(PermissionCodes.UsersManage, user.Id, ct);
            if (isLastAdmin)
            {
                return ServiceResult.Fail("不能停用最后一名具备用户管理权限的账号。");
            }
        }

        user.IsActive = isActive;
        db.AuditLogs.Add(new AuditLog
        {
            Action = isActive ? "启用用户" : "停用用户",
            EntityType = "User",
            EntityId = user.Id.ToString(),
            Detail = $"{(isActive ? "启用" : "停用")}用户 {user.Name}（{user.Account}）。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok(isActive ? "用户已启用。" : "用户已停用。");
    }

    private async Task<bool> IsLastActiveUserWithPermissionAsync(string permissionCode, Guid excludedUserId, CancellationToken ct)
    {
        var count = await db.Users.CountAsync(x =>
            x.Id != excludedUserId &&
            x.IsActive &&
            x.UserRoles.Any(role => role.Role.RolePermissions.Any(rp => rp.Permission.Code == permissionCode)), ct);
        return count == 0;
    }

    public async Task<ServiceResult<string>> ResetPasswordAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null)
        {
            return ServiceResult<string>.Fail("用户不存在。");
        }

        var temporary = $"Bs@{RandomNumberGenerator.GetInt32(100000, 999999)}";
        user.PasswordHash = PasswordHasher.Hash(temporary);
        db.AuditLogs.Add(new AuditLog
        {
            Action = "重置密码",
            EntityType = "User",
            EntityId = user.Id.ToString(),
            Detail = $"管理员重置用户 {user.Name}（{user.Account}）的密码。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult<string>.Ok(temporary, "密码已重置，请将临时密码交给用户。");
    }

    public async Task<ServiceResult> CreateRoleAsync(string code, string name, string? description, CancellationToken ct = default)
    {
        code = code.Trim().ToUpperInvariant();
        name = name.Trim();
        if (code.Length < 2 || name.Length < 2)
        {
            return ServiceResult.Fail("角色编码至少 2 个字符，角色名称至少 2 个字符。");
        }
        if (await db.Roles.AnyAsync(x => x.Code == code, ct))
        {
            return ServiceResult.Fail("角色编码已存在。");
        }

        var role = new Role { Code = code, Name = name, Description = description?.Trim() };
        db.Roles.Add(role);
        db.AuditLogs.Add(new AuditLog
        {
            Action = "新增角色",
            EntityType = "Role",
            EntityId = role.Id.ToString(),
            Detail = $"新增角色 {role.Name}（{role.Code}）。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("角色已创建，请继续分配权限。");
    }

    public async Task<IReadOnlySet<string>> GetRolePermissionsAsync(Guid roleId, CancellationToken ct = default)
    {
        var codes = await db.RolePermissions.AsNoTracking()
            .Where(x => x.RoleId == roleId)
            .Select(x => x.Permission.Code)
            .ToListAsync(ct);
        return codes.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<ServiceResult> UpdateRolePermissionsAsync(
        Guid roleId,
        IReadOnlyCollection<string> permissionCodes,
        CancellationToken ct = default)
    {
        var role = await db.Roles.Include(x => x.RolePermissions).SingleOrDefaultAsync(x => x.Id == roleId, ct);
        if (role is null)
        {
            return ServiceResult.Fail("角色不存在。");
        }

        var permissions = await db.Permissions
            .Where(x => permissionCodes.Contains(x.Code))
            .ToListAsync(ct);
        db.RolePermissions.RemoveRange(role.RolePermissions);
        role.RolePermissions.Clear();
        db.RolePermissions.AddRange(permissions.Select(permission =>
            new RolePermission { RoleId = role.Id, PermissionId = permission.Id }));
        db.AuditLogs.Add(new AuditLog
        {
            Action = "角色授权",
            EntityType = "Role",
            EntityId = role.Id.ToString(),
            Detail = $"更新角色 {role.Name} 的权限，共 {permissions.Count} 项。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("角色权限已保存。");
    }

    public async Task<IReadOnlySet<Guid>> GetUserRoleIdsAsync(Guid userId, CancellationToken ct = default)
    {
        var ids = await db.UserRoles.AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => x.RoleId)
            .ToListAsync(ct);
        return ids.ToHashSet();
    }

    public async Task<ServiceResult> UpdateUserRolesAsync(
        Guid userId,
        IReadOnlyCollection<Guid> roleIds,
        CancellationToken ct = default)
    {
        var user = await db.Users.Include(x => x.UserRoles).SingleOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null)
        {
            return ServiceResult.Fail("用户不存在。");
        }

        var distinctIds = roleIds.Distinct().ToList();
        var roles = await db.Roles.Where(x => distinctIds.Contains(x.Id)).ToListAsync(ct);
        if (roles.Count != distinctIds.Count || roles.Count == 0)
        {
            return ServiceResult.Fail("请至少选择一个有效角色。");
        }

        db.UserRoles.RemoveRange(user.UserRoles);
        user.UserRoles.Clear();
        db.UserRoles.AddRange(roles.Select(role => new UserRole { UserId = user.Id, RoleId = role.Id }));
        db.AuditLogs.Add(new AuditLog
        {
            Action = "用户授权",
            EntityType = "User",
            EntityId = user.Id.ToString(),
            Detail = $"调整用户 {user.Name} 的角色为：{string.Join("、", roles.Select(x => x.Name))}。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("用户角色已更新。");
    }

    public async Task<IReadOnlyList<TeacherLookupDto>> SearchTeachersAsync(string keyword, CancellationToken ct = default)
    {
        var query = db.Users.AsNoTracking()
            .Where(x => x.IsActive && x.UserRoles.Any(role =>
                role.Role.RolePermissions.Any(rp => rp.Permission.Code == PermissionCodes.TopicsCreate)));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            query = query.Where(x => x.Account.Contains(value) || x.Name.Contains(value));
        }
        return await query.OrderBy(x => x.Name)
            .Take(20)
            .Select(x => new TeacherLookupDto(x.Id, x.Account, x.Name))
            .ToListAsync(ct);
    }
}
