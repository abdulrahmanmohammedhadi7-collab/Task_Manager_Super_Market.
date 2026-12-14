using Api.IntegrationTests.Infrastructure;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Api.IntegrationTests.Users;

public class UsersAndAuthIntegrationTests : IntegrationTestBase
{
    public UsersAndAuthIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // رحلة المصادقة والمستخدمين الحقيقية: إنشاء مستخدم -> تسجيل دخول حقيقي بـ /api/users/login -> تغيير كلمة المرور -> الدخول بالجديدة -> تعطيل المستخدم -> رفض الدخول 403
    [Fact]
    public async Task Users_CreateRealLoginChangePasswordAndDeactivate_ShouldEnforceAuthAndJwtLifecycle()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var admin = await db.Users.FirstAsync(u => u.IsActive);
            // اختيار دور غير نظامي أو أول دور فعال (إن لم يوجد غير نظامي نستخدم الأول)
            var role = await db.Roles.FirstOrDefaultAsync(r => r.IsActive && !r.IsSystem)
                       ?? await db.Roles.FirstAsync(r => r.IsActive);
            return new { admin.UserId, admin.Username, role.RoleId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_USER", "DEACTIVATE_USER", "GET_USER_BY_ID");

        string newUsername = $"testusr_{Guid.NewGuid():N}"[..16];

        // 1) إنشاء مستخدم جديد عبر API
        var createRes = await Client.PostAsJsonAsync("/api/users", new
        {
            Username = newUsername,
            Password = "OldPassword123",
            RoleIds = new[] { seed.RoleId }
        });
        var createBody = await createRes.Content.ReadAsStringAsync();
        createRes.StatusCode.Should().Be(HttpStatusCode.Created, $"فشل إنشاء المستخدم: {createBody}");
        int newUserId = JsonDocument.Parse(createBody).RootElement.GetProperty("data").GetInt32();

        // 2) تسجيل دخول حقيقي بدون توكن مسبق عبر POST /api/users/login (AllowAnonymous)
        ClearAuth();
        var loginRes = await Client.PostAsJsonAsync("/api/users/login", new
        {
            Username = newUsername,
            Password = "OldPassword123"
        });
        var loginBody = await loginRes.Content.ReadAsStringAsync();
        loginRes.StatusCode.Should().Be(HttpStatusCode.OK, $"فشل تسجيل الدخول الحقيقي: {loginBody}");

        string realJwtToken = JsonDocument.Parse(loginBody).RootElement.GetProperty("data").GetProperty("token").GetString()!;
        realJwtToken.Should().NotBeNullOrWhiteSpace();

        // 3) تغيير كلمة المرور للمستخدم الجديد (مع صلاحية CHANGE_PASSWORD)
        AuthenticateAs(newUserId, newUsername, "CHANGE_PASSWORD");
        var changePwdRes = await Client.PutAsJsonAsync("/api/users/change-password", new
        {
            CurrentPassword = "OldPassword123",
            NewPassword = "NewPassword456",
            ConfirmNewPassword = "NewPassword456"
        });
        changePwdRes.StatusCode.Should().Be(HttpStatusCode.OK, await changePwdRes.Content.ReadAsStringAsync());

        // 4) التحقق من نجاح تسجيل الدخول بكلمة المرور الجديدة
        ClearAuth();
        var reloginRes = await Client.PostAsJsonAsync("/api/users/login", new
        {
            Username = newUsername,
            Password = "NewPassword456"
        });
        reloginRes.StatusCode.Should().Be(HttpStatusCode.OK, await reloginRes.Content.ReadAsStringAsync());

        // 5) تعطيل المستخدم من قِبل المدير -> محاولة الدخول بعدها تُرفض بـ 403 Forbidden!
        AuthenticateAs(seed.UserId, seed.Username, "DEACTIVATE_USER");
        var deactRes = await Client.PutAsync($"/api/users/{newUserId}/deactivate", null);
        deactRes.StatusCode.Should().Be(HttpStatusCode.OK, await deactRes.Content.ReadAsStringAsync());

        ClearAuth();
        var blockedLoginRes = await Client.PostAsJsonAsync("/api/users/login", new
        {
            Username = newUsername,
            Password = "NewPassword456"
        });
        blockedLoginRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
    // 2. الحالات السالبة لـ Login + الحظر التلقائي بعد 5 محاولات خاطئة (403) + إعادة التفعيل (Reactivate) والعودة للدخول (200) + عدم تسريب كلمة المرور
    [Fact]
    public async Task Login_NegativeCases_FiveFailedAttemptsLockout_And_ReactivateLifecycle_ShouldWorkOnSql()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var admin = await db.Users.FirstAsync(u => u.IsActive);
            var role = await db.Roles.FirstOrDefaultAsync(r => r.IsActive && !r.IsSystem)
                       ?? await db.Roles.FirstAsync(r => r.IsActive);
            return new { admin.UserId, admin.Username, role.RoleId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_USER", "REACTIVATE_USER");

        string username = $"lockusr_{Guid.NewGuid():N}"[..16];
        var createRes = await Client.PostAsJsonAsync("/api/users", new
        {
            Username = username,
            Password = "ValidPassword1",
            RoleIds = new[] { seed.RoleId }
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        int userId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 1) اسم مستخدم غير موجود -> 401، وحقول فارغة -> 400
        ClearAuth();
        (await Client.PostAsJsonAsync("/api/users/login", new { Username = "not_exist_999", Password = "ValidPassword1" })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Client.PostAsJsonAsync("/api/users/login", new { Username = username, Password = "" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PostAsJsonAsync("/api/users/login", new { Username = "", Password = "ValidPassword1" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2) أربع محاولات بكلمة مرور خاطئة -> 401، والخامسة تحظر الحساب تلقائياً -> 403!
        for (int i = 1; i <= 4; i++)
        {
            var wrongRes = await Client.PostAsJsonAsync("/api/users/login", new { Username = username, Password = "WrongPassword" });
            wrongRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var fifthRes = await Client.PostAsJsonAsync("/api/users/login", new { Username = username, Password = "WrongPassword" });
        fifthRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await ExecuteDbContextAsync(async db =>
        {
            var lockedUser = await db.Users.FirstAsync(u => u.UserId == userId);
            lockedUser.IsActive.Should().BeFalse();
            lockedUser.FailedLoginAttempts.Should().Be(5);
            lockedUser.DeactivatedDate.Should().NotBeNull();
        });

        // 3) إعادة تفعيل الحساب المحظور عبر PUT /api/users/{id}/reactivate -> يصفر المحاولات ويسمح بالدخول من جديد!
        AuthenticateAs(seed.UserId, seed.Username, "REACTIVATE_USER");
        var reactRes = await Client.PutAsync($"/api/users/{userId}/reactivate", null);
        reactRes.StatusCode.Should().Be(HttpStatusCode.OK, await reactRes.Content.ReadAsStringAsync());

        ClearAuth();
        var loginAfterReactivate = await Client.PostAsJsonAsync("/api/users/login", new { Username = username, Password = "ValidPassword1" });
        var loginBody = await loginAfterReactivate.Content.ReadAsStringAsync();
        loginAfterReactivate.StatusCode.Should().Be(HttpStatusCode.OK, loginBody);

        // التأكد أن الرد لا يسرب كلمة المرور أو الـ Hash
        loginBody.Should().NotContain("ValidPassword1");
        loginBody.ToLowerInvariant().Should().NotContain("passwordhash");
    }

    // 3. اختبارات JWT الحقيقية (مزوّر / منتهي الصلاحية -> 401) + مستخدمان بدورين حقيقيين في SQL (الأول يملك GET_USER_BY_ID -> 200، الثاني لا يملكها -> 403) + GetUsers
    [Fact]
    public async Task JwtValidation_And_TwoRealUsersWithDifferentRolesInSql_ShouldEnforceRealDynamicPermissions()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var admin = await db.Users.FirstAsync(u => u.IsActive);

            // التأكد من وجود صلاحيتي GET_USER_BY_ID و GET_ALL_USERS
            var getByIdPerm = await db.Permissions.FirstAsync(p => p.PermissionCode == "VIEW_USER_BY_ID" && p.IsActive);
            var otherPerm = await db.Permissions.FirstAsync(p => p.PermissionCode != "VIEW_USER_BY_ID" && p.IsActive);

            // إنشاء دورين حقيقيين في SQL: دور A يملك GET_USER_BY_ID، ودور B لا يملكها
            var roleWithPerm = new Role { RoleName = $"RoleA_{Guid.NewGuid():N}"[..16], IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId };
            var roleWithoutPerm = new Role { RoleName = $"RoleB_{Guid.NewGuid():N}"[..16], IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId };
            db.Roles.AddRange(roleWithPerm, roleWithoutPerm);
            await db.SaveChangesAsync();

            db.RolePermissions.AddRange(
                new RolePermission { RoleId = roleWithPerm.RoleId, PermissionId = getByIdPerm.PermissionId, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId },
                new RolePermission { RoleId = roleWithoutPerm.RoleId, PermissionId = otherPerm.PermissionId, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId });
            await db.SaveChangesAsync();

            return new { admin.UserId, admin.Username, RoleAId = roleWithPerm.RoleId, RoleBId = roleWithoutPerm.RoleId };
        });

        // 1) اختبار JWT غير صالح / مزوّر -> 401
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid.tampered.jwt");
        (await Client.GetAsync($"/api/users/{seed.UserId}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 2) اختبار JWT منتهي الصلاحية (موقّع بنفس المفتاح السري الحقيقي!) -> 401 (يثبت ValidateLifetime = true و ClockSkew = Zero)
        var config = Factory.Services.GetRequiredService<IConfiguration>();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Secret"]!));
        var expiredToken = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            notBefore: DateTime.UtcNow.AddHours(-2),
            expires: DateTime.UtcNow.AddMinutes(-5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));

        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expiredToken);
        (await Client.GetAsync($"/api/users/{seed.UserId}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 3) إنشاء المستخدمين A و B بـ API وتسجيل دخولهما الفعلي عبر /api/users/login واستخدام التوكنين الحقيقيين!
        AuthenticateAs(seed.UserId, seed.Username, "CREATE_USER", "VIEW_ALL_USERS");
        string userAName = $"usrA_{Guid.NewGuid():N}"[..14];
        string userBName = $"usrB_{Guid.NewGuid():N}"[..14];

        (await Client.PostAsJsonAsync("/api/users", new { Username = userAName, Password = "PasswordA1", RoleIds = new[] { seed.RoleAId } })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await Client.PostAsJsonAsync("/api/users", new { Username = userBName, Password = "PasswordB1", RoleIds = new[] { seed.RoleBId } })).StatusCode.Should().Be(HttpStatusCode.Created);

        ClearAuth();
        var loginA = await Client.PostAsJsonAsync("/api/users/login", new { Username = userAName, Password = "PasswordA1" });
        string tokenA = JsonDocument.Parse(await loginA.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("token").GetString()!;

        var loginB = await Client.PostAsJsonAsync("/api/users/login", new { Username = userBName, Password = "PasswordB1" });
        string tokenB = JsonDocument.Parse(await loginB.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("token").GetString()!;

        // المستخدم A يملك GET_USER_BY_ID -> ينجح 200، وللمستخدم غير الموجود -> 404
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);
        (await Client.GetAsync($"/api/users/{seed.UserId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/users/999999")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // المستخدم B لا يملك GET_USER_BY_ID -> يُرفض بـ 403 Forbidden!
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);
        (await Client.GetAsync($"/api/users/{seed.UserId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // فحص GET /api/users مع فلترة النشطين والمعطلين
        AuthenticateAs(seed.UserId, seed.Username, "VIEW_ALL_USERS");
        (await Client.GetAsync("/api/users?isActive=true")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/users?isActive=false")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 4. الحالات السالبة لـ ChangePassword + التحقق من تشفير كلمة المرور ورفض القديمة (401) + قواعد Deactivate (النفس 400، غير موجود 404، بدون صلاحية 403)
    [Fact]
    public async Task ChangePasswordAndDeactivate_NegativeCases_ShouldEnforceAllSecurityConstraintsOnSql()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var admin = await db.Users.FirstAsync(u => u.IsActive);
            var role = await db.Roles.FirstOrDefaultAsync(r => r.IsActive && !r.IsSystem)
                       ?? await db.Roles.FirstAsync(r => r.IsActive);
            return new { admin.UserId, admin.Username, role.RoleId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_USER");
        string username = $"pwdusr_{Guid.NewGuid():N}"[..16];

        var createRes = await Client.PostAsJsonAsync("/api/users", new { Username = username, Password = "InitPass1", RoleIds = new[] { seed.RoleId } });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        int userId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // منع تكرار نفس اسم المستخدم -> 400
        (await Client.PostAsJsonAsync("/api/users", new { Username = username, Password = "InitPass1", RoleIds = new[] { seed.RoleId } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // تغيير كلمة المرور بدون صلاحية -> 403
        AuthenticateAs(userId, username, "VIEW_ORDERS");
        (await Client.PutAsJsonAsync("/api/users/change-password", new { CurrentPassword = "InitPass1", NewPassword = "NewPass2", ConfirmNewPassword = "NewPass2" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // مع الصلاحية: حالية خاطئة (400)، تأكيد مختلف (400)، مطابقة للقديمة (400)
        AuthenticateAs(userId, username, "CHANGE_PASSWORD");
        (await Client.PutAsJsonAsync("/api/users/change-password", new { CurrentPassword = "Wrong", NewPassword = "NewPass2", ConfirmNewPassword = "NewPass2" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PutAsJsonAsync("/api/users/change-password", new { CurrentPassword = "InitPass1", NewPassword = "NewPass2", ConfirmNewPassword = "Other" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PutAsJsonAsync("/api/users/change-password", new { CurrentPassword = "InitPass1", NewPassword = "InitPass1", ConfirmNewPassword = "InitPass1" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // تغيير ناجح -> التأكد أن الكلمة في SQL مشفرة (Hash) وليست نصاً صريحاً، وأن القديمة تُرفض بـ 401
        (await Client.PutAsJsonAsync("/api/users/change-password", new { CurrentPassword = "InitPass1", NewPassword = "NewPass2", ConfirmNewPassword = "NewPass2" })).StatusCode.Should().Be(HttpStatusCode.OK);

        await ExecuteDbContextAsync(async db =>
        {
            var u = await db.Users.FirstAsync(x => x.UserId == userId);
            u.PasswordHash.Should().NotBe("NewPass2").And.NotBeNullOrWhiteSpace();
        });

        ClearAuth();
        (await Client.PostAsJsonAsync("/api/users/login", new { Username = username, Password = "InitPass1" })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // قواعد Deactivate: تعطيل النفس (400)، غير موجود (404)، بدون صلاحية (403)
        AuthenticateAs(seed.UserId, seed.Username, "DEACTIVATE_USER");
        (await Client.PutAsync($"/api/users/{seed.UserId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PutAsync("/api/users/999999/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        AuthenticateAs(userId, username, "VIEW_ORDERS");
        (await Client.PutAsync($"/api/users/{seed.UserId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // 5. تكامل RBAC الكامل: تجميع صلاحيات دورين -> استبعاد الدور/الصلاحية المعطّلة -> تعديل أدوار المستخدم (PUT) وسحب الصلاحية القديمة -> منع الدخول إذا تعطلت كل الأدوار (403)
    [Fact]
    public async Task Rbac_MultiRoleUnion_InactiveRoleExclusion_UpdateUserRolesSync_And_NoActiveRolesLoginBlock()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var admin = await db.Users.FirstAsync(u => u.IsActive);
            var perm1 = await db.Permissions.FirstAsync(p => p.PermissionCode == "VIEW_USER_BY_ID" && p.IsActive);
            var perm2 = await db.Permissions.FirstAsync(p => p.PermissionCode == "VIEW_ALL_CUSTOMERS" && p.IsActive);
            var perm3 = await db.Permissions.FirstAsync(p => p.PermissionCode == "VIEW_SUPPLIERS" && p.IsActive);

            var role1 = new Role { RoleName = $"RBAC1_{Guid.NewGuid():N}"[..16], IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId };
            var role2 = new Role { RoleName = $"RBAC2_{Guid.NewGuid():N}"[..16], IsSystem = false, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId };
            var inactiveRole = new Role { RoleName = $"RBAC_OFF_{Guid.NewGuid():N}"[..16], IsSystem = false, IsActive = false, DeactivatedByUserId = admin.UserId, DeactivatedDate = DateTime.UtcNow, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId };
            db.Roles.AddRange(role1, role2, inactiveRole);
            await db.SaveChangesAsync();

            // role1 يملك perm1 + (perm3 معطلة!)، role2 يملك perm2، inactiveRole يملك perm3
            db.RolePermissions.AddRange(
                new RolePermission { RoleId = role1.RoleId, PermissionId = perm1.PermissionId, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId },
                new RolePermission { RoleId = role1.RoleId, PermissionId = perm3.PermissionId, IsActive = false, DeactivatedByUserId = admin.UserId, DeactivatedDate = DateTime.UtcNow, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId },
                new RolePermission { RoleId = role2.RoleId, PermissionId = perm2.PermissionId, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId },
                new RolePermission { RoleId = inactiveRole.RoleId, PermissionId = perm3.PermissionId, IsActive = true, CreatedAt = DateTime.UtcNow, CreatedBy = admin.UserId, LastModified = DateTime.UtcNow, UserModified = admin.UserId });
            await db.SaveChangesAsync();

            return new { admin.UserId, admin.Username, Role1Id = role1.RoleId, Role2Id = role2.RoleId, InactiveRoleId = inactiveRole.RoleId };
        });

        AuthenticateAs(seed.UserId, seed.Username, "CREATE_USER", "UPDATE_USER", "DEACTIVATE_ROLE");
        string username = $"rbac_{Guid.NewGuid():N}"[..14];

        // 1) إنشاء المستخدم بدورين فعالين (role1 + role2) -> محاولة ربطه بالدور المعطل تُرفض (400)
        (await Client.PostAsJsonAsync("/api/users", new { Username = username, Password = "Password123", RoleIds = new[] { seed.Role1Id, seed.InactiveRoleId } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var createRes = await Client.PostAsJsonAsync("/api/users", new { Username = username, Password = "Password123", RoleIds = new[] { seed.Role1Id, seed.Role2Id } });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        int userId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        // 2) تسجيل الدخول الفعلي -> التوكن يجمع صلاحيات الدورين معاً (perm1 + perm2) ولا يأخذ الصلاحية المعطلة (perm3)!
        ClearAuth();
        var loginRes1 = await Client.PostAsJsonAsync("/api/users/login", new { Username = username, Password = "Password123" });
        string token1 = JsonDocument.Parse(await loginRes1.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("token").GetString()!;

        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);
        (await Client.GetAsync($"/api/users/{seed.UserId}")).StatusCode.Should().Be(HttpStatusCode.OK); // perm1 من role1
        (await Client.GetAsync("/api/customers")).StatusCode.Should().Be(HttpStatusCode.OK);            // perm2 من role2
        (await Client.GetAsync("/api/suppliers")).StatusCode.Should().Be(HttpStatusCode.Forbidden);     // perm3 المعطلة -> 403!

        // 3) تعديل المستخدم عبر PUT /api/users/{id}: سحب role1 وإبقاء role2 فقط -> عند الدخول التالي يفقد perm1!
        AuthenticateAs(seed.UserId, seed.Username, "UPDATE_USER");
        string updatedUsername = $"rbacU_{Guid.NewGuid():N}"[..14];
        (await Client.PutAsJsonAsync($"/api/users/{userId}", new { Username = updatedUsername, RoleIds = new[] { seed.Role2Id } })).StatusCode.Should().Be(HttpStatusCode.OK);

        ClearAuth();
        var loginRes2 = await Client.PostAsJsonAsync("/api/users/login", new { Username = updatedUsername, Password = "Password123" });
        string token2 = JsonDocument.Parse(await loginRes2.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("token").GetString()!;

        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);
        (await Client.GetAsync($"/api/users/{seed.UserId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden); // سُحبت perm1!
        (await Client.GetAsync("/api/customers")).StatusCode.Should().Be(HttpStatusCode.OK);                   // بقيت perm2!

        // 4) تعطيل الدور الوحيد المتبقي للمستخدم (role2) في SQL -> محاولة الدخول ترفض بـ 403 رغم أن المستخدم نفسه نشط!
        await ExecuteDbContextAsync(async db =>
        {
            var r2 = await db.Roles.FirstAsync(r => r.RoleId == seed.Role2Id);
            r2.IsActive = false;
            r2.DeactivatedByUserId = seed.UserId;
            r2.DeactivatedDate = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

        ClearAuth();
        (await Client.PostAsJsonAsync("/api/users/login", new { Username = updatedUsername, Password = "Password123" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // 6. إعادة تعيين كلمة المرور (ResetPassword) + منع تعطيل كاشير بوردية مفتوحة (409) + رفض JWT صحيح التوقيع لكن بلا UserId (401)
    [Fact]
    public async Task ResetPassword_DeactivateWithOpenPeriod_And_JwtMissingUserIdClaim_ShouldEnforceAllProtections()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var admin = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var role = await db.Roles.FirstOrDefaultAsync(r => r.IsActive && !r.IsSystem)
                       ?? await db.Roles.FirstAsync(r => r.IsActive);
            return new { admin.UserId, admin.Username, register.RegisterId, role.RoleId };
        });

        // 1) JWT موقّع بالمفتاح السري الحقيقي لكنه بدون Claim الـ UserId -> يجب أن يُرفض بـ 401 في الهاندلر!
        var config = Factory.Services.GetRequiredService<IConfiguration>();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Secret"]!));
        var tokenWithoutUserId = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: new[] { new System.Security.Claims.Claim("Permission", "CREATE_CATEGORY") },
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));

        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenWithoutUserId);
        (await Client.PostAsJsonAsync("/api/categories", new { Name = "بدون مستخدم", ParentCategoryId = (int?)null })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 2) إنشاء مستخدم + اختطاف 3 محاولات خاطئة -> ResetPassword بدون صلاحية (403) ثم بالصلاحية (200) -> يصفر المحاولات ويقبل الكلمة الجديدة!
        AuthenticateAs(seed.UserId, seed.Username, "CREATE_USER", "RESET_USER_PASSWORD", "DEACTIVATE_USER", "OPEN_PERIOD", "CLOSE_PERIOD");
        string cashierName = $"cash_{Guid.NewGuid():N}"[..14];

        var createRes = await Client.PostAsJsonAsync("/api/users", new { Username = cashierName, Password = "OldPass1", RoleIds = new[] { seed.RoleId } });
        int cashierId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        ClearAuth();
        for (int i = 0; i < 3; i++)
            await Client.PostAsJsonAsync("/api/users/login", new { Username = cashierName, Password = "Wrong" });

        // Reset بدون صلاحية -> 403
        AuthenticateAs(cashierId, cashierName, "VIEW_ORDERS");
        (await Client.PutAsJsonAsync($"/api/users/{cashierId}/reset-password", new { NewPassword = "ResetPass2" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Reset بصلاحية المدير -> 200 وتصفير FailedLoginAttempts
        AuthenticateAs(seed.UserId, seed.Username, "RESET_USER_PASSWORD", "DEACTIVATE_USER");
        (await Client.PutAsJsonAsync($"/api/users/{cashierId}/reset-password", new { NewPassword = "ResetPass2" })).StatusCode.Should().Be(HttpStatusCode.OK);

        await ExecuteDbContextAsync(async db =>
        {
            (await db.Users.FirstAsync(u => u.UserId == cashierId)).FailedLoginAttempts.Should().Be(0);
        });

        ClearAuth();
        (await Client.PostAsJsonAsync("/api/users/login", new { Username = cashierName, Password = "OldPass1" })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Client.PostAsJsonAsync("/api/users/login", new { Username = cashierName, Password = "ResetPass2" })).StatusCode.Should().Be(HttpStatusCode.OK);

        // 3) فتح وردية لهذا الكاشير -> محاولة تعطيله وهو فاتح وردية تُرفض بـ 409 Conflict! ثم إغلاقها وتعطيله بنجاح (200)
        AuthenticateAs(cashierId, cashierName, "OPEN_PERIOD", "CLOSE_PERIOD");
        var openRes = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية تمنع التعطيل", OpeningCashYER = 0m });
        int periodId = JsonDocument.Parse(await openRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        AuthenticateAs(seed.UserId, seed.Username, "DEACTIVATE_USER");
        (await Client.PutAsync($"/api/users/{cashierId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        AuthenticateAs(cashierId, cashierName, "CLOSE_PERIOD");
        (await Client.PostAsJsonAsync($"/api/periods/{periodId}/close", new { ActualCashYER = 0m })).StatusCode.Should().Be(HttpStatusCode.OK);

        AuthenticateAs(seed.UserId, seed.Username, "DEACTIVATE_USER");
        (await Client.PutAsync($"/api/users/{cashierId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}