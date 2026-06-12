using API.Exceptions;
using API.Security;
using API.Services;
using Application.DependencyInjection; 
using Application.Interfaces;
using Inferastructure.DependencyInjection;
using Microsoft.AspNetCore.Authorization;



var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddHttpContextAccessor(); 
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>(); 

// ?? Add Controllers
builder.Services.AddControllers();


// ?? OpenAPI / Swagger
builder.Services.AddOpenApi();

// ?? Add Infrastructure (DbContext + Repositories + SQL Connection)
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddApplication();

builder.Services.AddAuthorization(options =>
{
    // بدلاً من كتابة كل الصلاحيات يدوياً (وهذا مستحيل)، 
    // سنصنع "حارس ديناميكي" يقرأ الـ Policy ويفحص הـ Claim تلقائياً
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();


var app = builder.Build();

// ?? Development tools
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}



app.UseHttpsRedirection();


app.UseExceptionHandler();
app.UseStatusCodePages();


//[Authorize])
app.UseAuthentication();   
app.UseAuthorization();    


// ?? Map Controllers
app.MapControllers();

app.Run();