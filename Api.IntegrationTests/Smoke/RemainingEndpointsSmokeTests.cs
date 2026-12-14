using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Infrastructure;
using Domain.Constants;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Api.IntegrationTests.Smoke;

public class RemainingEndpointsSmokeTests : IntegrationTestBase
{
    public RemainingEndpointsSmokeTests(CustomWebApplicationFactory factory) : base(factory) { }

    // 1. فحص جميع مسارات LookupsController السبعة والتأكد من إرجاع 200 OK دون أخطاء EF أو DI
    [Fact]
    public async Task LookupsController_AllSevenEndpoints_ShouldReturn200Ok()
    {
        var user = await ExecuteDbContextAsync(db => db.Users.FirstAsync(u => u.IsActive));
        AuthenticateAs(user.UserId, user.Username);

        string[] lookupRoutes =
        [
            "/api/lookups/order-types",
            "/api/lookups/order-statuses",
            "/api/lookups/payment-statuses",
            "/api/lookups/account-types",
            "/api/lookups/inventory-reasons",
            "/api/lookups/promo-types",
            "/api/lookups/promotion-targets"
        ];

        foreach (string route in lookupRoutes)
        {
            var res = await Client.GetAsync(route);
            res.StatusCode.Should().Be(HttpStatusCode.OK, $"فشل مسار {route}: {await res.Content.ReadAsStringAsync()}");
        }
    }

    // 2. دورة حياة المواقع (Locations) وأجهزة الكاشير (Registers) عبر HTTP: إنشاء فرع -> ربط كاشير -> فحص منع ربط كاشير بمخزن (400) -> تعطيل وتفعيل
    [Fact]
    public async Task LocationsAndRegisters_FullCrudLifecycle_ShouldReturnSuccessWithoutSqlErrors()
    {
        var user = await ExecuteDbContextAsync(db => db.Users.FirstAsync(u => u.IsActive));
        AuthenticateAs(user.UserId, user.Username,
            "CREATE_LOCATION", "UPDATE_LOCATION", "DEACTIVATE_LOCATION", "REACTIVATE_LOCATION", "VIEW_ALL_LOCATIONS", "VIEW_LOCATION_BY_ID",
            "CREATE_REGISTER", "UPDATE_REGISTER", "DEACTIVATE_REGISTER", "REACTIVATE_REGISTER", "VIEW_ALL_REGISTERS", "VIEW_REGISTER_BY_ID", "VIEW_AVAILABLE_REGISTERS");

        // 1) Locations: إنشاء فرع (BRANCH) + تعديله + GET
        var createLocRes = await Client.PostAsJsonAsync("/api/locations", new
        {
            LocationName = $"فرع دخان {Guid.NewGuid():N}"[..20],
            LocationType = LocationTypes.Branch
        });
        createLocRes.StatusCode.Should().Be(HttpStatusCode.Created, await createLocRes.Content.ReadAsStringAsync());
        int branchId = JsonDocument.Parse(await createLocRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PutAsJsonAsync($"/api/locations/{branchId}", new
        {
            LocationName = $"فرع معدل {Guid.NewGuid():N}"[..20],
            LocationType = LocationTypes.Branch
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Client.GetAsync("/api/locations")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync($"/api/locations/{branchId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // إنشاء مخزن (WAREHOUSE) والتحقق من رفض ربط كاشير به (400)
        var createWhRes = await Client.PostAsJsonAsync("/api/locations", new
        {
            LocationName = $"مخزن دخان {Guid.NewGuid():N}"[..20],
            LocationType = LocationTypes.Warehouse
        });
        createWhRes.StatusCode.Should().Be(HttpStatusCode.Created);
        int warehouseId = JsonDocument.Parse(await createWhRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PostAsJsonAsync("/api/registers", new
        {
            RegisterName = $"كاشير مرفوض {Guid.NewGuid():N}"[..20],
            LocationId = warehouseId
        })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2) Registers على الفرع (BRANCH): Create -> Update -> GetAll -> GetAvailable -> GetById -> Deactivate -> Reactivate -> Deactivate
        var createRegRes = await Client.PostAsJsonAsync("/api/registers", new
        {
            RegisterName = $"كاشير دخان {Guid.NewGuid():N}"[..20],
            LocationId = branchId
        });
        createRegRes.StatusCode.Should().Be(HttpStatusCode.Created, await createRegRes.Content.ReadAsStringAsync());
        int regId = JsonDocument.Parse(await createRegRes.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetInt32();

        (await Client.PutAsJsonAsync($"/api/registers/{regId}", new
        {
            RegisterName = $"كاشير معدل {Guid.NewGuid():N}"[..20],
            LocationId = branchId
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Client.GetAsync("/api/registers")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync("/api/registers/available")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.GetAsync($"/api/registers/{regId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Client.PutAsync($"/api/registers/{regId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/registers/{regId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/registers/{regId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);

        // تعطيل الموقعين التجريبيين في النهاية لتبقى قاعدة الاختبار نظيفة
        (await Client.PutAsync($"/api/locations/{branchId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/locations/{branchId}/reactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/locations/{branchId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Client.PutAsync($"/api/locations/{warehouseId}/deactivate", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // 3. فحص Smoke Test لجميع مسارات الـ GET والاستعلامات المتبقية (Paged + Details) للتأكد من سلامة ترجمة LINQ و SQL Views
    [Fact]
    public async Task AllRemainingPagedAndDetailsQueries_ShouldTranslateAndReturn200Ok()
    {
        var seed = await ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.FirstAsync(u => u.IsActive);
            var customer = await db.Customers.FirstOrDefaultAsync(c => c.IsActive);
            var supplier = await db.Suppliers.FirstOrDefaultAsync(s => s.IsActive);
            return new { user.UserId, user.Username, CustomerId = customer?.CustomerId, SupplierId = supplier?.SupplierId };
        });

        AuthenticateAs(seed.UserId, seed.Username,
            "VIEW_ORDERS", "VIEW_ORDER_RETURNS",
            "VIEW_ALL_PURCHASE_INVOICES", "VIEW_ALL_PURCHASE_RETURNS",
            "VIEW_ALL_TRANSFER_ORDERS", "VIEW_ALL_PROMOTIONS",
            "VIEW_PAYMENT_BATCHES", "VIEW_TAX_CLASSES",
            "VIEW_ALL_CUSTOMERS", "GET_CUSTOMER_BY_ID", "CREATE_CUSTOMER_RECEIPT",
            "VIEW_SUPPLIERS", "VIEW_SUPPLIER_BY_ID", "VIEW_SUPPLIER_UNPAID_INVOICES");

        string[] pagedAndListRoutes =
        [
            "/api/orders?pageNumber=1&pageSize=10",
            "/api/orders/returns?pageNumber=1&pageSize=10",
            "/api/purchases?pageNumber=1&pageSize=10",
            "/api/purchases/returns?pageNumber=1&pageSize=10",
            "/api/transferorders?pageNumber=1&pageSize=10",
            "/api/promotions?pageNumber=1&pageSize=10",
            "/api/paymentbatches?pageNumber=1&pageSize=10",
            "/api/taxclasses",
            "/api/currencies",
            "/api/currencies/base",
            "/api/customers",
            "/api/suppliers"
        ];

        foreach (string route in pagedAndListRoutes)
        {
            var res = await Client.GetAsync(route);
            res.StatusCode.Should().Be(HttpStatusCode.OK, $"فشل مسار الاستعلام {route}: {await res.Content.ReadAsStringAsync()}");
        }

        if (seed.CustomerId.HasValue)
        {
            var cRes = await Client.GetAsync($"/api/customers/{seed.CustomerId.Value}");
            cRes.StatusCode.Should().Be(HttpStatusCode.OK, await cRes.Content.ReadAsStringAsync());

            var cUnpaidRes = await Client.GetAsync($"/api/customers/{seed.CustomerId.Value}/unpaid-orders");
            cUnpaidRes.StatusCode.Should().Be(HttpStatusCode.OK, await cUnpaidRes.Content.ReadAsStringAsync());
        }

        if (seed.SupplierId.HasValue)
        {
            var sRes = await Client.GetAsync($"/api/suppliers/{seed.SupplierId.Value}");
            sRes.StatusCode.Should().Be(HttpStatusCode.OK, await sRes.Content.ReadAsStringAsync());
        }
    }
}