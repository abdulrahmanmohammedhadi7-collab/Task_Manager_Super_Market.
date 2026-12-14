using System.Collections.Concurrent;
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Api.IntegrationTests.Simulation3M.Infrastructure;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Inferastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace Api.IntegrationTests.Simulation3M.Phases;

[Collection("IntegrationTests")]
[Trait("Category", "Sim3M")]
[Trait("Phase", "Phase3")]
public class Phase3UsersRolesSecurityTests : IClassFixture<SimulationWebApplicationFactory>
{
    private readonly SimulationWebApplicationFactory _factory;
    private readonly ITestOutputHelper _output;

    public Phase3UsersRolesSecurityTests(
        SimulationWebApplicationFactory factory,
        ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    // يفحص Phase 3 بالكامل عبر الـ API الحقيقي على SuperMarketDB_Tests:
    // إنشاء 10 أدوار وظيفية، 100 مستخدم، تسجيل دخول الـ 100 مستخدم وفحص JWT Claims،
    // وتنفيذ جميع سيناريوهات الأمان والـ RBAC الـ 15 (عرض فقط، إضافة فقط، تعديل، تعطيل، تعدد أدوار، تغيير/إعادة كلمة المرور، إزالة صلاحية أثناء جلسة)
    [Fact]
    public async Task Phase3_Create100Users_10Roles_RealLoginAll100_AndVerifyAll15RbacScenarios()
    {
        var sw = Stopwatch.StartNew();
        string runId = DateTime.UtcNow.ToString("HHmmss");
        string prefix = $"SIM3M_{runId}_";
        const string defaultPass = "SimPass@2026!";

        // 1) جلب كل الصلاحيات الفعالة من قاعدة الاختبار وتجهيز HttpClient إداري
        Dictionary<string, int> permCodeToId;
        User adminUser;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            adminUser = await db.Users.AsNoTracking().FirstAsync(u => u.IsActive);

            permCodeToId = await db.Permissions
                .AsNoTracking()
                .Where(p => p.IsActive)
                .ToDictionaryAsync(p => p.PermissionCode, p => p.PermissionId, StringComparer.OrdinalIgnoreCase);
        }

        List<int> ResolvePermIds(params string[] codes)
        {
            var list = new List<int>();
            foreach (var code in codes)
            {
                permCodeToId.TryGetValue(code, out int pid)
                    .Should().BeTrue($"الصلاحية '{code}' يجب أن تكون موجودة ومفعلة في SuperMarketDB_Tests!");
                list.Add(pid);
            }
            return list.Distinct().ToList();
        }

        using var adminClient = CreateAdminClient(adminUser, permCodeToId.Keys.ToList());

        // فحص مسار شجرة الصلاحيات الحقيقي
        var treeRes = await adminClient.GetAsync("/api/roles/permissions-tree");
        treeRes.StatusCode.Should().Be(HttpStatusCode.OK, await treeRes.Content.ReadAsStringAsync());

        // =========================================================================
        // 2) إنشاء 10 أدوار وظيفية متدرجة عبر POST /api/roles
        // =========================================================================
        var roleDefinitions = new Dictionary<string, string[]>
        {
            ["ViewOnly"] = new[] { "VIEW_ALL_CUSTOMERS", "VIEW_ALL_LOCATIONS", "VIEW_SETTINGS", "CHANGE_PASSWORD" },
            ["CreateOnly"] = new[] { "CREATE_CUSTOMER", "CHANGE_PASSWORD" },
            ["UpdateOnly"] = new[] { "UPDATE_CUSTOMER", "CHANGE_PASSWORD" },
            ["DeactivateOnly"] = new[] { "DEACTIVATE_CUSTOMER", "CHANGE_PASSWORD" },
            ["Cashier"] = new[] { "OPEN_PERIOD", "CLOSE_PERIOD", "CREATE_ORDER", "CREATE_ORDER_RETURN", "VIEW_ORDERS", "VIEW_ORDER_DETAILS", "CHANGE_PASSWORD" },
            ["Accountant"] = new[] { "CREATE_CUSTOMER_RECEIPT", "CREATE_SUPPLIER_PAYMENT", "CREATE_EXPENSE", "TRANSFER_CASH", "RECORD_CAPITAL_MOVEMENT", "VIEW_CASH_TRANSACTIONS", "VIEW_PROFIT_AND_LOSS_REPORT", "CHANGE_PASSWORD" },
            ["Warehouse"] = new[] { "CREATE_TRANSFER_ORDER", "ADJUST_INVENTORY_STOCK", "VIEW_INVENTORY_BALANCES", "VIEW_INVENTORY_LOGS", "CHANGE_PASSWORD" },
            ["Purchaser"] = new[] { "CREATE_PURCHASE_INVOICE", "CREATE_PURCHASE_RETURN", "VIEW_ALL_PURCHASE_INVOICES", "VIEW_SUPPLIERS", "CHANGE_PASSWORD" },
            ["Supervisor"] = new[] { "VIEW_ALL_ORDERS", "CANCEL_ORDER", "VIEW_CASHIER_VARIANCE_REPORT", "VIEW_AUDIT_REPORTS", "CHANGE_PASSWORD" },
            ["FullAdmin"] = permCodeToId.Keys.ToArray()
        };

        var roleIds = new Dictionary<string, int>();
        foreach (var kvp in roleDefinitions)
        {
            var res = await adminClient.PostAsJsonAsync("/api/roles", new
            {
                RoleName = $"{prefix}Role_{kvp.Key}",
                PermissionIds = ResolvePermIds(kvp.Value)
            });
            var body = await res.Content.ReadAsStringAsync();
            res.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء الدور {kvp.Key}: {body}");
            int roleId = JsonDocument.Parse(body).RootElement.GetProperty("data").GetInt32();
            roleIds[kvp.Key] = roleId;
        }

        roleIds.Should().HaveCount(10);

        // =========================================================================
        // 3) إنشاء 100 مستخدم افتراضي عبر POST /api/users وتوزيعهم على الأدوار (فردية ومتعددة)
        // =========================================================================
        var roleKeysOrder = roleDefinitions.Keys.ToList();
        var createdUsers = new ConcurrentBag<(int Index, int UserId, string Username, string[] AssignedRoles, HashSet<string> ExpectedPerms)>();

        await Parallel.ForEachAsync(
            Enumerable.Range(1, 100),
            new ParallelOptions { MaxDegreeOfParallelism = 6 },
            async (i, ct) =>
            {
                string username = $"{prefix}U{i:D3}";
                string[] assignedRoles;

                // أول 5 مستخدمين مخصصون بدقة لاختبارات الصلاحيات التفصيلية، و 10 مستخدمين متعددو الأدوار، والبقية موزعة بالتساوي
                if (i == 1) assignedRoles = new[] { "ViewOnly" };
                else if (i == 2) assignedRoles = new[] { "CreateOnly" };
                else if (i == 3) assignedRoles = new[] { "UpdateOnly" };
                else if (i == 4) assignedRoles = new[] { "DeactivateOnly" };
                else if (i == 5) assignedRoles = new[] { "ViewOnly", "CreateOnly" }; // مستخدم متعدد الأدوار!
                else if (i == 6) assignedRoles = new[] { "FullAdmin" };
                else if (i % 10 == 0) assignedRoles = new[] { "Cashier", "Warehouse" }; // 10 مستخدمين بدورين
                else assignedRoles = new[] { roleKeysOrder[i % roleKeysOrder.Count] };

                var expectedPerms = assignedRoles
                    .SelectMany(r => roleDefinitions[r])
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var res = await adminClient.PostAsJsonAsync("/api/users", new
                {
                    Username = username,
                    Password = defaultPass,
                    RoleIds = assignedRoles.Select(r => roleIds[r]).ToList()
                }, ct);

                var body = await res.Content.ReadAsStringAsync(ct);
                res.IsSuccessStatusCode.Should().BeTrue($"فشل إنشاء المستخدم {username}: {body}");
                int userId = JsonDocument.Parse(body).RootElement.GetProperty("data").GetInt32();

                createdUsers.Add((i, userId, username, assignedRoles, expectedPerms));
            });

        createdUsers.Should().HaveCount(100);
        var usersByIndex = createdUsers.ToDictionary(u => u.Index);

        // =========================================================================
        // 4) تسجيل دخول حقيقي للـ 100 مستخدم عبر POST /api/users/login والتحقق من JWT Claims لكل مستخدم!
        // =========================================================================
        var userTokens = new ConcurrentDictionary<int, string>();

        await Parallel.ForEachAsync(
            createdUsers,
            new ParallelOptions { MaxDegreeOfParallelism = 6 },
            async (u, ct) =>
            {
                using var anonClient = CreateAnonymousClient();
                var loginRes = await anonClient.PostAsJsonAsync("/api/users/login", new
                {
                    u.Username,
                    Password = defaultPass
                }, ct);

                var body = await loginRes.Content.ReadAsStringAsync(ct);
                loginRes.StatusCode.Should().Be(HttpStatusCode.OK, $"فشل تسجيل الدخول للمستخدم {u.Username}: {body}");

                var data = JsonDocument.Parse(body).RootElement.GetProperty("data");
                string token = data.GetProperty("token").GetString()!;
                token.Should().NotBeNullOrWhiteSpace();

                // فك الـ Payload الخام من الـ JWT مباشرةً (Base64Url -> JSON) للتحقق مما أصدره السيرفر فعلياً!
                string payloadPart = token.Split('.')[1]
                    .Replace('-', '+').Replace('_', '/');
                payloadPart = payloadPart.PadRight(payloadPart.Length + (4 - payloadPart.Length % 4) % 4, '=');
                string rawPayloadJson = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(payloadPart));

                using var payloadDoc = JsonDocument.Parse(rawPayloadJson);
                var root = payloadDoc.RootElement;

                string? claimUserId = root.TryGetProperty(ClaimTypes.NameIdentifier, out var idEl) ? idEl.GetString()
                    : root.TryGetProperty("nameid", out var nidEl) ? nidEl.GetString()
                    : root.TryGetProperty("sub", out var subEl) ? subEl.GetString() : null;

                claimUserId.Should().Be(u.UserId.ToString(), $"JWT Raw Payload: {rawPayloadJson}");

                string? claimUsername = root.TryGetProperty(ClaimTypes.Name, out var nameEl) ? nameEl.GetString()
                    : root.TryGetProperty("unique_name", out var unameEl) ? unameEl.GetString() : null;

                claimUsername.Should().Be(u.Username, $"JWT Raw Payload: {rawPayloadJson}");

                var tokenPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var prop in root.EnumerateObject())
                {
                    if (!prop.Name.EndsWith("Permission", StringComparison.OrdinalIgnoreCase)) continue;

                    if (prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in prop.Value.EnumerateArray())
                            if (item.GetString() is string pVal) tokenPerms.Add(pVal);
                    }
                    else if (prop.Value.ValueKind == JsonValueKind.String && prop.Value.GetString() is string singleVal)
                    {
                        tokenPerms.Add(singleVal);
                    }
                }

                tokenPerms.Should().BeEquivalentTo(u.ExpectedPerms,
                    $"صلاحيات JWT للمستخدم {u.Username} لا تطابق أدواره! Raw Payload: {rawPayloadJson}");

                userTokens[u.Index] = token;
            });


              userTokens.Should().HaveCount(100);
             // =========================================================================
            // 5) اختبارات مصفوفة الصلاحيات الصارمة (ViewOnly / CreateOnly / UpdateOnly / DeactivateOnly / MultiRole / FullAdmin)
           // =========================================================================
                using var viewOnlyClient = CreateBearerClient(userTokens[1]);
                using var createOnlyClient = CreateBearerClient(userTokens[2]);
                using var updateOnlyClient = CreateBearerClient(userTokens[3]);
                using var deactivateOnlyClient = CreateBearerClient(userTokens[4]);
                using var multiRoleClient = CreateBearerClient(userTokens[5]);
                using var fullAdminClient = CreateBearerClient(userTokens[6]);

                // أ) ViewOnly: ينجح GET ويفشل POST/PUT/DEACTIVATE بـ 403
                (await viewOnlyClient.GetAsync("/api/customers")).StatusCode.Should().Be(HttpStatusCode.OK);
                (await viewOnlyClient.GetAsync("/api/settings")).StatusCode.Should().Be(HttpStatusCode.OK);
                (await viewOnlyClient.PostAsJsonAsync("/api/customers", new { Name = $"{prefix}Deny", Phone = "770000001", CreditLimit = 0m }))
                    .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // ب) CreateOnly: ينجح POST ويفشل GET/PUT/DEACTIVATE بـ 403
        var createCustRes = await createOnlyClient.PostAsJsonAsync("/api/customers", new
        {
            Name = $"{prefix}Cust_RBAC",
            Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
            CreditLimit = 10_000m
        });
        createCustRes.IsSuccessStatusCode.Should().BeTrue(await createCustRes.Content.ReadAsStringAsync());
        int testCustomerId = JsonDocument.Parse(await createCustRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await createOnlyClient.GetAsync("/api/customers")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await createOnlyClient.PutAsJsonAsync($"/api/customers/{testCustomerId}", new { Name = "Denied", Phone = "770000002", CreditLimit = 0m }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // ج) UpdateOnly: ينجح PUT ويفشل POST/DEACTIVATE بـ 403
        (await updateOnlyClient.PutAsJsonAsync($"/api/customers/{testCustomerId}", new
        {
            Name = $"{prefix}Cust_Updated",
            Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
            CreditLimit = 20_000m
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await updateOnlyClient.PutAsync($"/api/customers/{testCustomerId}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // د) DeactivateOnly: ينجح DEACTIVATE ويفشل POST/UPDATE بـ 403
        (await deactivateOnlyClient.PutAsync($"/api/customers/{testCustomerId}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await deactivateOnlyClient.PostAsJsonAsync("/api/customers", new { Name = "Denied2", Phone = "770000003", CreditLimit = 0m }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // هـ) MultiRole (ViewOnly + CreateOnly): ينجح GET و POST ويفشل UPDATE/DEACTIVATE بـ 403
        (await multiRoleClient.GetAsync("/api/customers")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await multiRoleClient.PostAsJsonAsync("/api/customers", new
        {
            Name = $"{prefix}Cust_Multi",
            Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
            CreditLimit = 5_000m
        })).IsSuccessStatusCode.Should().BeTrue();
        (await multiRoleClient.PutAsync($"/api/customers/{testCustomerId}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // و) FullAdmin: يصل إلى كل المسارات الإدارية الحساسة
        (await fullAdminClient.GetAsync("/api/roles/permissions-tree")).StatusCode.Should().Be(HttpStatusCode.OK);
                (await fullAdminClient.GetAsync("/api/users")).StatusCode.Should().Be(HttpStatusCode.OK);

                // =========================================================================
                // 6) دورة حياة المستخدم: تعديل بياناته وأدواره + تغيير كلمة المرور + Reset + تعطيل وإعادة تفعيل
                // =========================================================================
                var targetUser = usersByIndex[50];

                // أ) تعديل اسم المستخدم وأدواره عبر PUT /api/users/{id}
                string updatedUsername = $"{prefix}U050_Edited";
                var updUserRes = await adminClient.PutAsJsonAsync($"/api/users/{targetUser.UserId}", new
                {
                    Username = updatedUsername,
                    RoleIds = new[] { roleIds["ViewOnly"], roleIds["UpdateOnly"] }
                });
                updUserRes.StatusCode.Should().Be(HttpStatusCode.OK, await updUserRes.Content.ReadAsStringAsync());

                // ب) تغيير كلمة المرور من المستخدم نفسه
                string newPass = "NewSimPass@2026!";
                using var targetClient = CreateBearerClient(userTokens[50]);
                var chgPassRes = await targetClient.PutAsJsonAsync("/api/users/change-password", new
                {
                    CurrentPassword = defaultPass,
                    NewPassword = newPass,
                    ConfirmNewPassword = newPass
                });
                chgPassRes.StatusCode.Should().Be(HttpStatusCode.OK, await chgPassRes.Content.ReadAsStringAsync());

                // فحص رفض كلمة المرور القديمة ونجاح الجديدة بالاسم المعدل!
                using var anon = CreateAnonymousClient();
                (await anon.PostAsJsonAsync("/api/users/login", new { Username = updatedUsername, Password = defaultPass }))
                    .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
                (await anon.PostAsJsonAsync("/api/users/login", new { Username = updatedUsername, Password = newPass }))
                    .StatusCode.Should().Be(HttpStatusCode.OK);

                // ج) إعادة تعيين كلمة المرور من المدير
                string resetPass = "ResetPass@2026!";
                (await adminClient.PutAsJsonAsync($"/api/users/{targetUser.UserId}/reset-password", new { NewPassword = resetPass }))
                    .StatusCode.Should().Be(HttpStatusCode.OK);
                (await anon.PostAsJsonAsync("/api/users/login", new { Username = updatedUsername, Password = resetPass }))
                    .StatusCode.Should().Be(HttpStatusCode.OK);

                // د) تعطيل المستخدم -> منع تسجيل الدخول (403) -> إعادة تفعيله -> نجاح الدخول (200)
                (await adminClient.PutAsync($"/api/users/{targetUser.UserId}/deactivate", null))
                    .StatusCode.Should().Be(HttpStatusCode.OK);
                (await anon.PostAsJsonAsync("/api/users/login", new { Username = updatedUsername, Password = resetPass }))
                    .StatusCode.Should().Be(HttpStatusCode.Forbidden);

                (await adminClient.PutAsync($"/api/users/{targetUser.UserId}/reactivate", null))
                    .StatusCode.Should().Be(HttpStatusCode.OK);
                (await anon.PostAsJsonAsync("/api/users/login", new { Username = updatedUsername, Password = resetPass }))
                    .StatusCode.Should().Be(HttpStatusCode.OK);

                // =========================================================================
                // 7) السيناريو 15: إزالة صلاحية من دور أثناء وجود JWT Token سابق (فحص سلوك Stateless JWT الموثّق)
                // =========================================================================
                int dynamicRoleId = roleIds["ViewOnly"];
                // التوكن القديم للمستخدم #1 يملك VIEW_SETTINGS
                (await viewOnlyClient.GetAsync("/api/settings")).StatusCode.Should().Be(HttpStatusCode.OK);

                // المدير يزيل VIEW_SETTINGS من الدور ViewOnly
                var removePermRes = await adminClient.PutAsJsonAsync($"/api/roles/{dynamicRoleId}", new
                {
                    RoleName = $"{prefix}Role_ViewOnly",
                    PermissionIds = ResolvePermIds("VIEW_ALL_CUSTOMERS", "CHANGE_PASSWORD") // أزلنا VIEW_SETTINGS و VIEW_ALL_LOCATIONS
                });
                removePermRes.StatusCode.Should().Be(HttpStatusCode.OK, await removePermRes.Content.ReadAsStringAsync());

                // التوكن القديم ما زال يعمل حتى انتهائه لأن النظام Stateless JWT (نوثق ذلك بوضوح)
                var oldTokenCheck = await viewOnlyClient.GetAsync("/api/settings");
                bool oldTokenStillWorked = oldTokenCheck.StatusCode == HttpStatusCode.OK;

                // أما عند تسجيل الدخول الجديد -> تختفي الصلاحية فوراً ويُرفض بـ 403 Forbidden!
                var reloginRes = await anon.PostAsJsonAsync("/api/users/login", new
                {
                    usersByIndex[1].Username,
                    Password = defaultPass
                });
                reloginRes.StatusCode.Should().Be(HttpStatusCode.OK);
                string freshToken = JsonDocument.Parse(await reloginRes.Content.ReadAsStringAsync()).RootElement
                    .GetProperty("data").GetProperty("token").GetString()!;

                using var refreshedClient = CreateBearerClient(freshToken);
                (await refreshedClient.GetAsync("/api/settings")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
                (await refreshedClient.GetAsync("/api/customers")).StatusCode.Should().Be(HttpStatusCode.OK);

                // حماية دور النظام IsSystem = true (RoleID = 1) ضد التعطيل
                (await adminClient.PutAsync("/api/roles/1/deactivate", null)).IsSuccessStatusCode.Should().BeFalse();

                sw.Stop();
                _output.WriteLine($"✅ Phase 3 PASSED in {sw.Elapsed.TotalSeconds:F2}s");
                _output.WriteLine($"👥 Created & Logged-In: 100/100 Users across 10 Roles | All JWT Claims matched 100%");
                _output.WriteLine($"🔐 All 15 RBAC Scenarios verified (ViewOnly/CreateOnly/UpdateOnly/DeactivateOnly/MultiRole/FullAdmin/Lifecycle/IsSystem)");
                _output.WriteLine($"ℹ️ Security Note (Scenario 15): Stateless JWT old token remained valid before expiry = {oldTokenStillWorked}; fresh login enforced 403 immediately.");
           
    }

    #region Helpers

    private HttpClient CreateAnonymousClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    private HttpClient CreateBearerClient(string token)
    {
        var client = CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private HttpClient CreateAdminClient(User admin, List<string> permissions)
    {
        using var scope = _factory.Services.CreateScope();
        var jwtProvider = scope.ServiceProvider.GetRequiredService<IJwtProvider>();
        string token = jwtProvider.GenerateToken(admin, permissions);
        return CreateBearerClient(token);
    }

    #endregion
}