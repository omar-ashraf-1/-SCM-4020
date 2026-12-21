using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using ServiceA;
using ServiceA.Models;
using Grpc.Core;
using CoreWCF;
using CoreWCF.Configuration;
using CoreWCF.Description;
using ServiceA.Soap;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
builder.Services.AddSingleton<CapacityClient>();
builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelMetadata();
builder.Services.AddSingleton<AvailabilitySoapService>();

var jwt = builder.Configuration.GetSection("Jwt");
var signingKey = jwt["SigningKey"] ?? Environment.GetEnvironmentVariable("JWT_SIGNING_KEY");
if (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
    throw new InvalidOperationException("Set Jwt:SigningKey (or JWT_SIGNING_KEY) to a random secret of at least 32 bytes.");
var issuer = jwt["Issuer"] ?? "SCM-4020";
var audience = jwt["Audience"] ?? "SCM-4020-Clients";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.Name
        };
        // Browsers cannot set Authorization headers during a WebSocket handshake.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments("/ws"))
                    context.Token = token;
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();
var metadata = app.Services.GetRequiredService<ServiceMetadataBehavior>();
metadata.HttpGetEnabled = true;
metadata.HttpsGetEnabled = false;
app.MapOpenApi();

app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "SCM-4020 API v1");
});
app.UseWebSockets();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => "Service A - Transactions is running.");

// Development-only local token issuer. Replace with a real identity provider in production.
app.MapPost("/auth/token", (TokenRequest request) =>
{
    if (request.Username is not ("student" or "admin") || request.Password != "SCM4020-local-only")
        return Results.Unauthorized();
    var claims = new List<Claim>
    {
        new(ClaimTypes.Name, request.Username),
        new(ClaimTypes.Role, request.Username == "admin" ? "Admin" : "User")
    };
    var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256);
    var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
        issuer, audience, claims, DateTime.UtcNow, DateTime.UtcNow.AddMinutes(30), credentials);
    return Results.Ok(new { access_token = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token), token_type = "Bearer", expires_in = 1800 });
});

app.MapPost("/admin/reset", async (CapacityClient client) =>
{
    try
    {
        var result = await client.Reset();
        if (!result.Success) return Results.BadRequest(result.Message);
        await TransactionStore.Lock.WaitAsync();
        try { TransactionStore.Transactions.Clear(); }
        finally { TransactionStore.Lock.Release(); }
        return Results.Ok(new { message = "Transactions and capacities reset to assignment-config.json initial state." });
    }
    catch (RpcException) { return Results.Problem(title: "Capacity service unavailable", statusCode: 502); }
}).RequireAuthorization(policy => policy.RequireRole("Admin"));

app.MapGet("/api/resources/{id}/availability", async (string id, CapacityClient client) =>
{
    try
    {
        var result = await client.GetAvailability(id);
        return Results.Ok(new { result.ResourceId, result.TotalCapacity, result.AvailableSeats });
    }
    catch (RpcException ex)
    {
        return Results.Problem(title: "Could not retrieve availability", detail: ex.Status.Detail, statusCode: ex.StatusCode == StatusCode.NotFound ? 404 : 502);
    }
}).RequireAuthorization();

app.MapGet("/api/transactions", async () =>
{
    await TransactionStore.Lock.WaitAsync();
    try { return Results.Ok(TransactionStore.Transactions); }
    finally { TransactionStore.Lock.Release(); }
}).RequireAuthorization();

app.MapGet("/api/transactions/{id:guid}", async (Guid id) =>
{
    await TransactionStore.Lock.WaitAsync();
    try
    {
        var item = TransactionStore.Transactions.FirstOrDefault(t => t.Id == id);
        if (item is null) return Results.NotFound("Transaction not found.");
        return Results.Ok(item);
    }
    finally { TransactionStore.Lock.Release(); }
}).RequireAuthorization();

app.MapPost("/api/transactions", async (CreateTransactionRequest request, CapacityClient client) =>
{
    if (string.IsNullOrWhiteSpace(request.TeamId) || string.IsNullOrWhiteSpace(request.CourseId) || string.IsNullOrWhiteSpace(request.ResourceId))
        return Results.BadRequest("TeamId, CourseId and ResourceId are required.");
    if (request.Seats is < 1 or > 5) return Results.BadRequest("Seats must be between 1 and 5.");

    await TransactionStore.Lock.WaitAsync();
    try
    {
        if (TransactionStore.Transactions.Any(t => t.TeamId == request.TeamId && t.CourseId == request.CourseId && t.IsActive))
            return Results.Conflict("This team already has an active enrolment in this course.");
        var reserve = await client.ReserveSeats(request.ResourceId, request.Seats);
        if (!reserve.Success) return Results.BadRequest(reserve.Message);
        var transaction = new Transaction { TeamId = request.TeamId, CourseId = request.CourseId, ResourceId = request.ResourceId, Seats = request.Seats };
        TransactionStore.Transactions.Add(transaction);
        await WsNotifier.PublishAsync(client, transaction, transaction.ResourceId, "created");
        return Results.Created($"/api/transactions/{transaction.Id}", transaction);
    }
    catch (RpcException) { return Results.Problem(title: "Capacity service unavailable", statusCode: 502); }
    finally { TransactionStore.Lock.Release(); }
}).RequireAuthorization();

app.MapPut("/api/transactions/{id:guid}", async (Guid id, UpdateTransactionRequest request, CapacityClient client) =>
{
    if (string.IsNullOrWhiteSpace(request.ResourceId)) return Results.BadRequest("ResourceId is required.");
    if (request.Seats is < 1 or > 5) return Results.BadRequest("Seats must be between 1 and 5.");
    await TransactionStore.Lock.WaitAsync();
    try
    {
        var transaction = TransactionStore.Transactions.FirstOrDefault(t => t.Id == id);
        if (transaction is null) return Results.NotFound("Transaction not found.");
        if (!transaction.IsActive) return Results.Conflict("Transaction is not active.");
        var oldResource = transaction.ResourceId;
        var oldSeats = transaction.Seats;
        if (oldResource == request.ResourceId)
        {
            var difference = request.Seats - oldSeats;
            if (difference > 0)
            {
                var reserve = await client.ReserveSeats(request.ResourceId, difference);
                if (!reserve.Success) return Results.BadRequest(reserve.Message);
            }
            else if (difference < 0)
            {
                var release = await client.ReleaseSeats(oldResource, -difference);
                if (!release.Success) return Results.BadRequest(release.Message);
            }
        }
        else
        {
            var reserve = await client.ReserveSeats(request.ResourceId, request.Seats);
            if (!reserve.Success) return Results.BadRequest(reserve.Message);
            try
            {
                var release = await client.ReleaseSeats(oldResource, oldSeats);
                if (!release.Success)
                {
                    await client.ReleaseSeats(request.ResourceId, request.Seats);
                    return Results.BadRequest(release.Message);
                }
            }
            catch
            {
                await client.ReleaseSeats(request.ResourceId, request.Seats);
                throw;
            }
        }
        transaction.ResourceId = request.ResourceId;
        transaction.Seats = request.Seats;
        if (oldResource != request.ResourceId) await WsNotifier.PublishAsync(client, transaction, oldResource, "updated");
        await WsNotifier.PublishAsync(client, transaction, request.ResourceId, "updated");
        return Results.Ok(transaction);
    }
    catch (RpcException) { return Results.Problem(title: "Capacity service unavailable", statusCode: 502); }
    finally { TransactionStore.Lock.Release(); }
}).RequireAuthorization(policy => policy.RequireRole("Admin"));

app.MapDelete("/api/transactions/{id:guid}", async (Guid id, CapacityClient client) =>
{
    await TransactionStore.Lock.WaitAsync();
    try
    {
        var transaction = TransactionStore.Transactions.FirstOrDefault(t => t.Id == id);
        if (transaction is null) return Results.NotFound("Transaction not found.");
        if (!transaction.IsActive) return Results.Conflict("Transaction already cancelled.");
        var release = await client.ReleaseSeats(transaction.ResourceId, transaction.Seats);
        if (!release.Success) return Results.BadRequest(release.Message);
        transaction.IsActive = false;
        await WsNotifier.PublishAsync(client, transaction, transaction.ResourceId, "cancelled");
        return Results.NoContent();
    }
    catch (RpcException) { return Results.Problem(title: "Capacity service unavailable", statusCode: 502); }
    finally { TransactionStore.Lock.Release(); }
}).RequireAuthorization(policy => policy.RequireRole("Admin"));

// Persistent WebSocket: send {"action":"subscribe","resourceId":"4020-R1"}.
app.MapGet("/ws", async (HttpContext context) =>
{
    if (!context.WebSockets.IsWebSocketRequest) { context.Response.StatusCode = 400; return; }
    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    var buffer = new byte[4096];
    string? subscribedResource = null;
    while (socket.State == WebSocketState.Open)
    {
        WebSocketReceiveResult result;
        using var ms = new MemoryStream();
        do
        {
            result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), context.RequestAborted);
            if (result.MessageType == WebSocketMessageType.Close) break;
            ms.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);
        if (result.MessageType == WebSocketMessageType.Close) break;
        try
        {
            using var doc = JsonDocument.Parse(ms.ToArray());
            var action = doc.RootElement.GetProperty("action").GetString();
            var resourceId = doc.RootElement.GetProperty("resourceId").GetString();
            if (action != "subscribe" || string.IsNullOrWhiteSpace(resourceId))
                throw new InvalidOperationException("Send action=subscribe and a valid resourceId.");
            // Validate the resource against Service B before acknowledging.
            var client = context.RequestServices.GetRequiredService<CapacityClient>();
            await client.GetAvailability(resourceId);
            subscribedResource = resourceId;
            await WsNotifier.AddAsync(resourceId, socket);
            await WsNotifier.SendAsync(socket, new { type = "subscribed", resourceId, message = "Subscription confirmed" });
        }
        catch (Exception ex)
        {
            await WsNotifier.SendAsync(socket, new { type = "error", message = ex.Message });
        }
    }
    if (subscribedResource is not null) WsNotifier.Remove(subscribedResource, socket);
    if (socket.State == WebSocketState.Open) await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", CancellationToken.None);
}).RequireAuthorization();

app.UseServiceModel(serviceBuilder =>
{
    serviceBuilder.AddService<AvailabilitySoapService>();
    serviceBuilder.AddServiceEndpoint<AvailabilitySoapService, IAvailabilitySoapService>(new CoreWCF.BasicHttpBinding(), "/Soap/Availability");
});

app.Run();

public record CreateTransactionRequest(string TeamId, string CourseId, string ResourceId, int Seats);
public record UpdateTransactionRequest(string ResourceId, int Seats);
public record TokenRequest(string Username, string Password);

public static class WsNotifier
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentDictionary<WebSocket, byte>> Subscribers = new();
    public static async Task AddAsync(string resource, WebSocket socket)
    {
        var group = Subscribers.GetOrAdd(resource, _ => new());
        group.TryAdd(socket, 0);
        await Task.CompletedTask;
    }
    public static void Remove(string resource, WebSocket socket)
    {
        if (Subscribers.TryGetValue(resource, out var group)) group.TryRemove(socket, out _);
    }
    public static async Task SendAsync(WebSocket socket, object payload)
    {
        if (socket.State != WebSocketState.Open) return;
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
        await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
    }
    public static async Task PublishAsync(CapacityClient client, Transaction transaction, string resourceId, string eventType)
    {
        if (!Subscribers.TryGetValue(resourceId, out var group)) return;
        int remaining;
        try { remaining = (await client.GetAvailability(resourceId)).AvailableSeats; }
        catch { return; } // Notification failure must not undo a committed transaction.
        var payload = new { transactionId = transaction.Id, resourceId, eventType, remainingCapacity = remaining };
        foreach (var socket in group.Keys)
        {
            try { await SendAsync(socket, payload); }
            catch { group.TryRemove(socket, out _); }
        }
    }
}
