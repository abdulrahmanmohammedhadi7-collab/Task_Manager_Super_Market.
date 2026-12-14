using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Api.IntegrationTests.Currencies;

public class CurrenciesManagementIntegrationTests : IntegrationTestBase
{
    public CurrenciesManagementIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    // يفحص دورة حياة العملة الكاملة على SQL Server:
    // إضافة عملة جديدة (EUR) مع سعر صرف -> تعديل اسمها -> منع تعطيل العملة الأساسية (409) ->
    // ربطها بمورد ومنع تعطيلها (409) -> تعطيل المورد ثم نجاح تعطيل العملة -> إعادة تفعيلها -> حذفها لاحقاً بعد الفحص!
    [Fact]
    public async Task Currencies_CreateUpdateDeactivateWithDependencyProtectionAndReactivate_ShouldWorkEndToEnd()
    {
        int adminId = await ExecuteDbContextAsync(async db => (await db.Users.FirstAsync(u => u.IsActive)).UserId);
        AuthenticateAs(adminId, "admin",
            "CREATE_CURRENCY", "UPDATE_CURRENCY", "DEACTIVATE_CURRENCY", "REACTIVATE_CURRENCY",
            "CREATE_SUPPLIER", "DEACTIVATE_SUPPLIER");

        // توليد رمز 3 أحرف فريد (مثلاً XAA..XZZ) لتجنب التصادم في قاعدة الاختبار
        string uniqueCode = $"X{(char)('A' + Random.Shared.Next(26))}{(char)('A' + Random.Shared.Next(26))}";
        string uniqueName = $"عملة اختبار {uniqueCode}";

        // 1) إنشاء عملة جديدة مع سعر صرف افتتاحي 1650
        var createRes = await Client.PostAsJsonAsync("/api/currencies", new
        {
            CurrencyCode = uniqueCode.ToLowerInvariant(),
            CurrencyName = uniqueName,
            Symbol = "€",
            InitialExchangeRate = 1_650m
        });
        var createBody = await createRes.Content.ReadAsStringAsync();
        createRes.StatusCode.Should().Be(HttpStatusCode.Created, createBody);
        int currencyId = JsonDocument.Parse(createBody).RootElement.GetProperty("data").GetInt32();

        try
        {
            // التحقق من حفظ العملة بأحرف كبيرة وحفظ سعر الصرف
            await ExecuteDbContextAsync(async db =>
            {
                var c = await db.Currencies.FirstAsync(x => x.CurrencyId == currencyId);
                c.CurrencyCode.Should().Be(uniqueCode);
                c.IsActive.Should().BeTrue();
                c.IsBase.Should().BeFalse();

                (await db.ExchangeRates.AnyAsync(r => r.CurrencyId == currencyId && r.IsCurrent && r.RateToLocal == 1_650m)).Should().BeTrue();
            });

            // 2) تعديل اسم العملة ورمزها (مع منع تغيير CurrencyCode لأنها ارتبطت بسعر صرف -> 409)
            (await Client.PutAsJsonAsync($"/api/currencies/{currencyId}", new
            {
                CurrencyCode = "ZZZ",
                CurrencyName = $"{uniqueName} محدث",
                Symbol = "E"
            })).StatusCode.Should().Be(HttpStatusCode.Conflict);

            (await Client.PutAsJsonAsync($"/api/currencies/{currencyId}", new
            {
                CurrencyCode = uniqueCode,
                CurrencyName = $"{uniqueName} محدث",
                Symbol = "E"
            })).StatusCode.Should().Be(HttpStatusCode.OK);

            // 3) منع تعطيل العملة الأساسية (YER = 1 -> 409 Conflict)
            (await Client.PutAsync($"/api/currencies/{CurrencyConsts.YER}/deactivate", null))
                .StatusCode.Should().Be(HttpStatusCode.Conflict);

            // 4) إنشاء مورد فعال بهذه العملة -> يجب منع تعطيل العملة (409 Conflict)!
            var suppRes = await Client.PostAsJsonAsync("/api/suppliers", new
            {
                Name = $"مورد {uniqueCode}",
                Phone = $"77{Random.Shared.Next(1000000, 9999999)}",
                Notes = "اختبار حماية العملة",
                DefaultCurrencyId = currencyId
            });
            suppRes.IsSuccessStatusCode.Should().BeTrue(await suppRes.Content.ReadAsStringAsync());
            int suppId = JsonDocument.Parse(await suppRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

            (await Client.PutAsync($"/api/currencies/{currencyId}/deactivate", null))
                .StatusCode.Should().Be(HttpStatusCode.Conflict);

            // 5) تعطيل المورد -> الآن ينجح تعطيل العملة (200 OK)، ثم تنجح إعادة تفعيلها (200 OK)!
            (await Client.PutAsync($"/api/suppliers/{suppId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await Client.PutAsync($"/api/currencies/{currencyId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await Client.PutAsync($"/api/currencies/{currencyId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            // تنظيف سجلات الاختبار المرجعية من قاعدة الاختبار
            await ExecuteDbContextAsync(async db =>
            {
                await db.Suppliers.Where(s => s.DefaultCurrencyId == currencyId).ExecuteDeleteAsync();
                await db.ExchangeRates.Where(r => r.CurrencyId == currencyId).ExecuteDeleteAsync();
                await db.Currencies.Where(c => c.CurrencyId == currencyId).ExecuteDeleteAsync();
            });
        }
    }
}