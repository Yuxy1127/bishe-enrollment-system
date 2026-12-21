using System.Security.Cryptography;
using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;

namespace BiShe.Infrastructure;

public sealed class AccountService(AppDbContext db) : IAccountService
{
    public async Task<CurrentUserDto?> ValidateLoginAsync(string account, string password, CancellationToken ct = default)
    {
        // 认证入口：只查询启用账号，并用 PasswordHasher.Verify 校验 PBKDF2 密码哈希。
        // 返回的 CurrentUserDto 只包含身份信息，密码和哈希不会放入 Cookie。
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

    public async Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking()
            .Include(x => x.UserRoles)
            .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == userId && x.IsActive, ct);
        if (user is null)
        {
            return null;
        }

        return new UserProfileDto(
            user.Id,
            user.Account,
            user.Name,
            user.Email,
            user.Major,
            user.UserRoles.Select(x => x.Role.Name).OrderBy(x => x).ToList());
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
        // RBAC0 权限是用户全部角色权限的并集：UserRoles -> RolePermissions -> Permissions。
        // Distinct 去除多个角色重复授予的权限；同时检查 IsActive，停用账号即使持有旧 Cookie 也拿不到权限。
        // 这里每次请求都读取数据库，因此修改角色或权限后无需用户重新登录即可生效。
        // 取舍：这会让每个受保护请求多一次权限查询；当前数据规模可接受，用户量大时可增加短时缓存并在授权变更时清理。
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
        // 创建用户时同时写入 Users 与 UserRoles，并记录审计日志；角色决定后续请求能获得哪些权限。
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
        // 停用只影响登录和权限查询，不会删除 UserRoles 绑定；
        // 因此停用用户仍占用角色用户数，删除角色前必须先解除该用户的角色关联。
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
        // RBAC0 数据驱动入口：教学秘书等新角色只需写入 Roles 表，不需要增加角色枚举或修改授权代码。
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

    public async Task<ServiceResult> DeleteRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        // 安全删除规则：内置角色不能删除；仍分配给用户的角色必须先解除关联，避免静默剥夺用户权限。
        var role = await db.Roles
            .Include(x => x.RolePermissions)
            .SingleOrDefaultAsync(x => x.Id == roleId, ct);
        if (role is null)
        {
            return ServiceResult.Fail("角色不存在。");
        }
        if (role.IsSystem)
        {
            return ServiceResult.Fail("系统内置角色不能删除。");
        }
        var assignedUserCount = await db.UserRoles.CountAsync(x => x.RoleId == roleId, ct);
        if (assignedUserCount > 0)
        {
            return ServiceResult.Fail($"该角色仍分配给 {assignedUserCount} 名用户，请先取消用户角色关联。");
        }

        // 同一 SaveChanges 中删除权限关联、角色本身并写入审计日志，由 EF Core 事务保证原子性。
        db.RolePermissions.RemoveRange(role.RolePermissions);
        db.Roles.Remove(role);
        db.AuditLogs.Add(new AuditLog
        {
            Action = "删除角色",
            EntityType = "Role",
            EntityId = role.Id.ToString(),
            Detail = $"删除角色 {role.Name}（{role.Code}）。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("角色已删除。");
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
        // 角色授权保存到 RolePermissions 关系表；权限会在下一次请求调用 GetPermissionsAsync 时实时生效。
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
        // 当前规则要求用户始终至少保留一个角色；如果停用账号需要清空全部角色，
        // 需要把这里改为“停用账号允许 0 个角色”，否则必须先改分配其他角色才能删除原角色。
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

}
