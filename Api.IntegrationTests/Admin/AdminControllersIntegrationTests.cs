using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Admin;

public class AdminControllersIntegrationTests : IntegrationTestBase
{
    public AdminControllersIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. رحلة الحسابات المالية عبر HTTP: إنشاء -> GET -> تعديل -> منع تعطيل الصندوق #1 (400) -> منع تغيير النوع/التعطيل بعد حركة مالية (409) -> تصفير الرصيد ثم تعطيل وتفعيل
    [Fact]
    public async Task FinancialAccounts_Lifecycle_SystemAndNonZeroBalanceProtection_ShouldWorkOnSql()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            return new { user.UserId, user.Username };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_FINANCIAL_ACCOUNT", "UPDATE_FINANCIAL_ACCOUNT", "DEACTIVATE_FINANCIAL_ACCOUNT", "REACTIVATE_FINANCIAL_ACCOUNT", "VIEW_FINANCIAL_ACCOUNTS_By_ID", "VIEW_FINANCIAL_ACCOUNTS");

        // 1) إنشاء حساب بنكي جديد + فحص GET
        var createRes = await Client.PostAsJsonAsync("/api/financialaccounts", new
        {
            AccountName = $"بنك إداري {Guid.NewGuid():N}"[..20],
            AccountTypeId = AccountTypeConsts.Bank,
            BaseCurrencyId = CurrencyConsts.YER
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created, await createRes.Content.ReadAsStringAsync());
        int accountId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.GetAsync("/api/financialaccounts")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync($"/api/financialaccounts/{accountId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 2) منع تعطيل الحساب النظامي رقم 1 (الصندوق الرئيسي) -> 400
        (await Client.PutAsync($"/api/financialaccounts/{SystemAccountConsts.MainCashAccountId}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3) إضافة حركة مالية +5,000 على الحساب -> بعدها يُمنع تغيير نوعه (409) ويُمنع تعطيله لوجود رصيد (409)
        var txId = await ExecuteDbContextAsync(async db =>
        {
            var tx = new CashTransaction
            {
                CurrencyId = CurrencyConsts.YER,
                MethodId = PaymentMethodConsts.BankTransfer,
                AccountId = accountId,
                TransactionType = TransactionTypes.Capital,
                CashFlowDirection = CashFlowDirections.In,
                IsIncome = true,
                OriginalAmount = 5_000m,
                ExchangeRateUsed = 1m,
                AmountYer = 5_000m,
                ReferenceNumber = $"FA-{Guid.NewGuid():N}"[..12],
                Notes = "إيداع مؤقت",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = seed.UserId,
                LastModified = DateTime.UtcNow,
                UserModified = seed.UserId
            };
            db.CashTransactions.Add(tx);
            await db.SaveChangesAsync();
            return tx.TransactionId;
        });

        (await Client.PutAsJsonAsync($"/api/financialaccounts/{accountId}", new
        {
            AccountName = $"بنك إداري {Guid.NewGuid():N}"[..20],
            AccountTypeId = AccountTypeConsts.Credit, // محاولة تغيير النوع
            BaseCurrencyId = CurrencyConsts.YER
        })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await Client.PutAsync($"/api/financialaccounts/{accountId}/deactivate", null))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 4) تعديل الاسم فقط ينجح (200)، وبعد تصفير الرصيد (تعطيل الحركة) ينجح تعطيل الحساب وإعادة تفعيله!
        (await Client.PutAsJsonAsync($"/api/financialaccounts/{accountId}", new
        {
            AccountName = $"بنك معدل {Guid.NewGuid():N}"[..20],
            AccountTypeId = AccountTypeConsts.Bank,
            BaseCurrencyId = CurrencyConsts.YER
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        await ExecuteDbContextAsync(async db =>
        {
            var tx = await db.CashTransactions.FirstAsync(c => c.TransactionId == txId);
            tx.IsActive = false;
            tx.DeactivatedByUserId = seed.UserId;
            tx.DeactivatedDate = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

        (await Client.PutAsync($"/api/financialaccounts/{accountId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/financialaccounts/{accountId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 2. رحلة الأدوار والصلاحيات عبر HTTP: إنشاء دور -> GET (الكل + التفاصيل + شجرة الصلاحيات) -> تعديل -> حماية الدور النظامي (400) -> منع التعطيل لوجود مستخدمين (409) -> تعطيل وتفعيل
    [Fact]
    public async Task Roles_Lifecycle_SystemProtectionAndActiveUsersBlock_ShouldWorkOnSql()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var admin = await db.Users.FirstAsync(u => u.IsActive);
            var sysRole = await db.Roles.FirstOrDefaultAsync(r => r.IsSystem && r.IsActive);
            var perms = await db.Permissions.Where(p => p.IsActive).Take(2).Select(p => p.PermissionId).ToListAsync();
            return new { admin.UserId, admin.Username, SysRoleId = sysRole?.RoleId, Perm1 = perms[0], Perm2 = perms[1] };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "CREATE_ROLE", "UPDATE_ROLE", "DEACTIVATE_ROLE", "REACTIVATE_ROLE",
            "GET_ALL_ROLES", "GET_ROLE_BY_ID", "GET_PERMISSION_TREE", "CREATE_USER");

        // 1) إنشاء دور مخصص + فحص مسارات GET
        var createRes = await Client.PostAsJsonAsync("/api/roles", new
        {
            RoleName = $"دور اختبار {Guid.NewGuid():N}"[..20],
            PermissionIds = new[] { seed.Perm1 }
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created, await createRes.Content.ReadAsStringAsync());
        int roleId = JsonDocument.Parse(await createRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.GetAsync("/api/roles")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync($"/api/roles/{roleId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/roles/permissions-tree")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 2) تعديل الدور وصلاحياته
        (await Client.PutAsJsonAsync($"/api/roles/{roleId}", new
        {
            RoleName = $"دور معدل {Guid.NewGuid():N}"[..20],
            PermissionIds = new[] { seed.Perm1, seed.Perm2 }
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        // 3) حماية الدور النظامي (IsSystem = true) من التعديل والتعطيل
        if (seed.SysRoleId.HasValue)
        {
            (await Client.PutAsJsonAsync($"/api/roles/{seed.SysRoleId.Value}", new { RoleName = "تعديل مرفوض", PermissionIds = new[] { seed.Perm1 } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await Client.PutAsync($"/api/roles/{seed.SysRoleId.Value}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        // 4) ربط الدور بمستخدم جديد -> منع تعطيل الدور (409) -> بعد تعطيل المستخدم ينجح تعطيل الدور وتفعيله
        var usrRes = await Client.PostAsJsonAsync("/api/users", new
        {
            Username = $"rusr_{Guid.NewGuid():N}"[..14],
            Password = "Password123",
            RoleIds = new[] { roleId }
        });
        int newUserId = JsonDocument.Parse(await usrRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PutAsync($"/api/roles/{roleId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        await ExecuteDbContextAsync(async db =>
        {
            var ur = await db.UserRoles.FirstAsync(x => x.UserId == newUserId && x.RoleId == roleId);
            ur.IsActive = false;
            ur.DeactivatedByUserId = seed.UserId;
            ur.DeactivatedDate = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

        (await Client.PutAsync($"/api/roles/{roleId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/roles/{roleId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 3. الإعدادات (تحديث + مسح SettingsCache + GET pos/all) والورديات (GET current/all/summary + تعطيل وردية فارغة + منع تعطيل وردية عليها حركة)
    [Fact]
    public async Task SettingsCacheInvalidation_And_PeriodsQueriesAndDeactivate_ShouldWorkOnSql()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var register = await db.Registers.FirstAsync(r => r.IsActive);
            var roundingSetting = await db.Settings.FirstAsync(s => s.SettingKey == SettingKeys.EnableRounding100);
            return new { user.UserId, user.Username, register.RegisterId, OriginalRoundingValue = roundingSetting.SettingValue };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "UPDATE_SETTINGS", "VIEW_SETTINGS", "OPEN_PERIOD", "DEACTIVATE_PERIOD",
            "VIEW_ALL_PERIODS", "VIEW_PERIOD_BY_ID", "RECORD_CAPITAL_MOVEMENT", "VIEW_OPEND_PERIOD");

        // 1) الإعدادات: GET + PUT + التحقق من تحديث الكاش الفعلي ثم إعادة القيمة الأصلية
        (await Client.GetAsync("/api/settings")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/settings/pos")).StatusCode.Should().Be(HttpStatusCode.OK);

        string toggledValue = seed.OriginalRoundingValue.Equals("true", StringComparison.OrdinalIgnoreCase) ? "false" : "true";
        var updSettingsRes = await Client.PutAsJsonAsync("/api/settings", new
        {
            Items = new[] { new { SettingKey = SettingKeys.EnableRounding100, SettingValue = toggledValue, Description = (string?)null } }
        });
        updSettingsRes.StatusCode.Should().Be(HttpStatusCode.OK, await updSettingsRes.Content.ReadAsStringAsync());

        using (var scope = Factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ISettingsCacheService>();
            (await cache.GetBoolAsync(SettingKeys.EnableRounding100)).Should().Be(bool.Parse(toggledValue));
        }

        // إعادة القيمة الأصلية حتى لا تتأثر اختبارات المبيعات اللاحقة
        await Client.PutAsJsonAsync("/api/settings", new
        {
            Items = new[] { new { SettingKey = SettingKeys.EnableRounding100, SettingValue = seed.OriginalRoundingValue, Description = (string?)null } }
        });

        // 2) الورديات: فتح وردية فارغة -> GET current/all/summary -> تعطيلها بنجاح (200)
        var open1Res = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية فارغة للتعطيل", OpeningCashYER = 0m });
        int emptyPeriodId = JsonDocument.Parse(await open1Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.GetAsync("/api/periods/current")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/periods?pageNumber=1&pageSize=10")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync($"/api/periods/{emptyPeriodId}/summary")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Client.PutAsync($"/api/periods/{emptyPeriodId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        // 3) فتح وردية جديدة + تسجيل حركة مالية عليها -> محاولة تعطيلها تُرفض برمز 409 Conflict!
        var open2Res = await Client.PostAsJsonAsync("/api/periods/open", new { RegisterId = seed.RegisterId, Name = "وردية عليها حركة", OpeningCashYER = 1_000m });
        int activePeriodId = JsonDocument.Parse(await open2Res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PostAsJsonAsync("/api/cashtransactions/capital", new
        {
            AccountId = 1,
            MethodId = PaymentMethodConsts.Cash,
            CurrencyId = 1,
            OriginalAmount = 500m,
            ExchangeRate = 1m,
            IsDeposit = true,
            PeriodId = activePeriodId,
            Notes = "حركة تمنع التعطيل"
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        (await Client.PutAsync($"/api/periods/{activePeriodId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}

/*أم مراجعة قائمة الاستعداد للإنتاج (Production Checklist) (إخفاء InnerException، تأكيد SuperMarketDB، إلخ)؟*/