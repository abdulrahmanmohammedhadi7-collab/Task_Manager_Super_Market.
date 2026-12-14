using System.Net.Http.Headers;
using Application.Interfaces.Services;
using Domain.Entities;
using Inferastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Infrastructure;

[Collection("IntegrationTests")]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected readonly CustomWebApplicationFactory Factory;
    protected readonly HttpClient Client;

    protected IntegrationTestBase(CustomWebApplicationFactory factory)
    {
        Factory = factory;
        // استخدام https://localhost لتجنب أي إعادة توجيه من UseHttpsRedirection
        Client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
    }

    // يعمل تلقائياً قبل كل اختبار لتصفير الجداول الحركية والكاش
    public async Task InitializeAsync()
    {
        await Factory.ResetDatabaseAndCachesAsync();
        ClearAuth();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // توليد JWT Token حقيقي باستخدام IJwtProvider الفعلي للنظام وإرفاقه في HttpClient
    protected void AuthenticateAs(int userId, string username, params string[] permissions)
    {
        using var scope = Factory.Services.CreateScope();
        var jwtProvider = scope.ServiceProvider.GetRequiredService<IJwtProvider>();

        var user = new User { UserId = userId, Username = username, IsActive = true };
        string token = jwtProvider.GenerateToken(user, permissions.ToList());

        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    protected void ClearAuth()
    {
        Client.DefaultRequestHeaders.Authorization = null;
    }

    // تنفيذ عمليات قراءة/تجهيز مباشرة على AppDbContext الحقيقي للتحقق من SQL Server
    protected async Task<TResult> ExecuteDbContextAsync<TResult>(Func<AppDbContext, Task<TResult>> action)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await action(db);
    }

    protected async Task ExecuteDbContextAsync(Func<AppDbContext, Task> action)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await action(db);
    }
}