using CarService.Contracts;
using CarService.Data;
using CarService.Modules.Auth;
using CarService.Modules.Common;
using CarService.Modules.Customers;
using CarService.Modules.Orders;
using CarService.Modules.Parts;
using CarService.Modules.Reports;
using CarService.Modules.Users;
using CarService.Modules.Vehicles;
using CarService.Server;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
// Как и у настольного приложения: CARSERVICE_DB_PASSWORD — пароль PostgreSQL, Database__Host и т. д. — параметры базы.
builder.Configuration.AddEnvironmentVariables("CARSERVICE_");
var settings = builder.Configuration.GetSection("Database").Get<DatabaseSettings>() ?? new DatabaseSettings();

builder.Services.AddCarServiceData(settings);
// Сервисы модулей создаются на каждый запрос: у каждого запроса своя сессия сотрудника.
builder.Services.AddScoped<ISessionContext, SessionContext>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IVehicleService, VehicleService>();
builder.Services.AddScoped<IPartService, PartService>();
builder.Services.AddScoped<IServiceOrderService, ServiceOrderService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddSingleton<ServerSessions>();

var app = builder.Build();

// Сервер сам создаёт базу и таблицы при первом запуске.
await app.Services.GetRequiredService<DatabaseInitializer>().InitializeAsync(CancellationToken.None);

// Проверка входа: все /api/* кроме входа и первичной настройки требуют токен сессии.
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    if (path.StartsWithSegments("/api") && !path.StartsWithSegments("/api/auth/login") && !path.StartsWithSegments("/api/setup"))
    {
        var header = context.Request.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ", StringComparison.Ordinal) ? header.Substring(7).Trim() : "";
        var sessions = context.RequestServices.GetRequiredService<ServerSessions>();
        var user = token.Length == 0 ? null : sessions.Find(token);
        if (user is null)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new ApiErrorDto(ErrorCodes.Unauthorized, "Требуется вход в систему."));
            return;
        }
        var factory = context.RequestServices.GetRequiredService<IDbContextFactory<CarServiceDbContext>>();
        await using (var db = await factory.CreateDbContextAsync(context.RequestAborted))
        {
            if (!await db.Users.AnyAsync(x => x.Id == user.Id && x.IsActive, context.RequestAborted))
            {
                sessions.Close(token);
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new ApiErrorDto(ErrorCodes.Unauthorized, "Учётная запись заблокирована. Войдите снова."));
                return;
            }
        }
        context.RequestServices.GetRequiredService<ISessionContext>().SignIn(user);
        context.Items["token"] = token;
    }
    await next(context);
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// Первичная настройка
app.MapGet("/api/setup/status", async (IAuthService auth, CancellationToken ct) =>
    Results.Ok(new SetupStatusDto(await auth.HasUsersAsync(ct))));
app.MapPost("/api/setup/admin", async (CreateUserRequest request, IAuthService auth, CancellationToken ct) =>
    Reply(await auth.RegisterFirstAdministratorAsync(request, ct)));

// Вход и выход
app.MapPost("/api/auth/login", async (LoginRequest request, IAuthService auth, ServerSessions sessions, CancellationToken ct) =>
{
    var result = await auth.LoginAsync(request, ct);
    if (!result.IsSuccess || result.Value is null)
        return Results.Json(result.Error, statusCode: StatusCodes.Status401Unauthorized);
    return Results.Ok(new LoginResponseDto(sessions.Open(result.Value), result.Value));
});
app.MapPost("/api/auth/logout", (HttpContext context, ServerSessions sessions) =>
{
    sessions.Close(context.Items["token"] as string ?? "");
    return Results.NoContent();
});
app.MapGet("/api/auth/me", (ISessionContext session) => Results.Ok(session.CurrentUser));

// Сотрудники (права проверяет UserService: только администратор)
app.MapGet("/api/users", async (IUserService users, CancellationToken ct) => Results.Ok(await users.ListAsync(ct)));
app.MapPost("/api/users", async (CreateUserRequest request, IUserService users, CancellationToken ct) =>
    Reply(await users.CreateAsync(request, ct)));
app.MapPost("/api/users/{id:guid}/active", async (Guid id, SetActiveRequest request, IUserService users, ServerSessions sessions, CancellationToken ct) =>
{
    var result = await users.SetActiveAsync(id, request.IsActive, ct);
    if (result.IsSuccess && !request.IsActive)
        sessions.CloseAll(id);
    return Reply(result);
});

// Клиенты
app.MapGet("/api/customers", async (string? search, ICustomerService customers, CancellationToken ct) =>
    Results.Ok(await customers.ListAsync(search, ct)));
app.MapPost("/api/customers", async (SaveCustomerRequest request, ICustomerService customers, CancellationToken ct) =>
    Reply(await customers.CreateAsync(request, ct)));
app.MapPut("/api/customers/{id:guid}", async (Guid id, SaveCustomerRequest request, ICustomerService customers, CancellationToken ct) =>
    Reply(await customers.UpdateAsync(id, request, ct)));
app.MapDelete("/api/customers/{id:guid}", async (Guid id, ICustomerService customers, CancellationToken ct) =>
    Reply(await customers.DeleteAsync(id, ct)));

// Автомобили
app.MapGet("/api/vehicles", async (Guid? customerId, string? search, IVehicleService vehicles, CancellationToken ct) =>
    Results.Ok(await vehicles.ListAsync(customerId, search, ct)));
app.MapPost("/api/vehicles", async (SaveVehicleRequest request, IVehicleService vehicles, CancellationToken ct) =>
    Reply(await vehicles.CreateAsync(request, ct)));
app.MapPut("/api/vehicles/{id:guid}", async (Guid id, SaveVehicleRequest request, IVehicleService vehicles, CancellationToken ct) =>
    Reply(await vehicles.UpdateAsync(id, request, ct)));
app.MapDelete("/api/vehicles/{id:guid}", async (Guid id, IVehicleService vehicles, CancellationToken ct) =>
    Reply(await vehicles.DeleteAsync(id, ct)));

// Склад
app.MapGet("/api/parts", async (string? search, bool? lowStock, IPartService parts, CancellationToken ct) =>
    Results.Ok(await parts.ListAsync(search, lowStock ?? false, ct)));
app.MapPost("/api/parts", async (SavePartRequest request, IPartService parts, CancellationToken ct) =>
    Reply(await parts.CreateAsync(request, ct)));
app.MapPut("/api/parts/{id:guid}", async (Guid id, SavePartRequest request, IPartService parts, CancellationToken ct) =>
    Reply(await parts.UpdateAsync(id, request, ct)));
app.MapPost("/api/parts/{id:guid}/receive", async (Guid id, StockReceiptRequest request, IPartService parts, CancellationToken ct) =>
    Reply(await parts.ReceiveAsync(id, request, ct)));
app.MapPost("/api/parts/{id:guid}/adjust", async (Guid id, StockAdjustmentRequest request, IPartService parts, CancellationToken ct) =>
    Reply(await parts.AdjustStockAsync(id, request, ct)));
app.MapDelete("/api/parts/{id:guid}", async (Guid id, IPartService parts, CancellationToken ct) =>
    Reply(await parts.DeleteAsync(id, ct)));

// Заказы
app.MapGet("/api/orders", async (OrderStatus? status, string? search, IServiceOrderService orders, CancellationToken ct) =>
    Results.Ok(await orders.ListAsync(new OrderFilter(status, search), ct)));
app.MapGet("/api/orders/{id:guid}", async (Guid id, IServiceOrderService orders, CancellationToken ct) =>
    Reply(await orders.GetAsync(id, ct)));
app.MapPost("/api/orders", async (CreateServiceOrderRequest request, IServiceOrderService orders, CancellationToken ct) =>
    Reply(await orders.CreateAsync(request, ct)));
app.MapPost("/api/orders/{id:guid}/status", async (Guid id, ChangeOrderStatusRequest request, IServiceOrderService orders, CancellationToken ct) =>
    Reply(await orders.ChangeStatusAsync(id, request, ct)));
app.MapPost("/api/orders/{id:guid}/works", async (Guid id, AddWorkItemRequest request, IServiceOrderService orders, CancellationToken ct) =>
    Reply(await orders.AddWorkAsync(id, request, ct)));
app.MapPut("/api/orders/{id:guid}/works/{workId:guid}", async (Guid id, Guid workId, AddWorkItemRequest request, IServiceOrderService orders, CancellationToken ct) =>
    Reply(await orders.UpdateWorkAsync(id, workId, request, ct)));
app.MapDelete("/api/orders/{id:guid}/works/{workId:guid}", async (Guid id, Guid workId, IServiceOrderService orders, CancellationToken ct) =>
    Reply(await orders.RemoveWorkAsync(id, workId, ct)));
app.MapPost("/api/orders/{id:guid}/parts", async (Guid id, AddPartToOrderRequest request, IServiceOrderService orders, CancellationToken ct) =>
    Reply(await orders.AddPartAsync(id, request, ct)));
app.MapDelete("/api/orders/{id:guid}/parts/{orderPartId:guid}", async (Guid id, Guid orderPartId, IServiceOrderService orders, CancellationToken ct) =>
    Reply(await orders.RemovePartAsync(id, orderPartId, ct)));

// Сводка
app.MapGet("/api/dashboard", async (DateOnly? today, IDashboardService dashboard, CancellationToken ct) =>
    Results.Ok(await dashboard.GetAsync(today ?? DateOnly.FromDateTime(DateTime.Today), ct)));

app.Run();

// Ошибка бизнес-правила возвращается клиенту как ApiErrorDto с кодом 422.
static IResult Reply(OperationResult result) => result switch
{
    { IsSuccess: false } => Results.Json(result.Error, statusCode: StatusCodes.Status422UnprocessableEntity),
    _ => ValueOf(result)
};

static IResult ValueOf(OperationResult result)
{
    var property = result.GetType().GetProperty("Value");
    return property is null ? Results.NoContent() : Results.Ok(property.GetValue(result));
}

public partial class Program;
