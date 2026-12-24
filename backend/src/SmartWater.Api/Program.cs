using System.Text.Json.Serialization;
using Carter;
using MQTTnet;
using Microsoft.AspNetCore.SignalR;
using SmartWater.Api.BackgroundServices;
using SmartWater.Api.Messaging;
using SmartWater.Application.Extensions;
using SmartWater.Infrastructure.Extensions;
using SmartWater.Api.Dashboard;
using SmartWater.Api.Hubs;
using SmartWater.Application.Abstractions.Dashboard;


var builder = WebApplication.CreateBuilder(args);


// Add services to the container.

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAuthorization();

var allowedOrigins =
    builder.Configuration["Cors:AllowedOrigins"]
    .Split(',',
     StringSplitOptions.RemoveEmptyEntries | 
     StringSplitOptions.TrimEntries)
    ?? [];
var corsEnvValue = builder.Configuration["Cors:AllowedOrigins"] ?? "Not set";

builder.Services.AddCors(options =>
{
    options.AddPolicy("DashboardClient", policy =>
    {
        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});   
builder.Services.AddSingleton(_ =>
{
    var factory = new MqttClientFactory();
    return factory.CreateMqttClient();
});

builder.Services.Configure<MqttOptions>(
    builder.Configuration.GetSection(MqttOptions.SectionName));

builder.Services.AddHostedService<MqttBackgroundService>();
builder.Services.AddHostedService<OutboxBackgroundService>();
builder.Services.AddHostedService<ValveCommandExpirationBackgroundWorker>();

builder.Services.AddOptions<DeviceHeartbeatOptions>()
    .Bind(builder.Configuration.GetSection(DeviceHeartbeatOptions.SectionName))
    .Validate(
        x => x.OfflineAfterSeconds > 0 && x.CheckIntervalSeconds > 0,
        "DeviceHeartbeat intervals must be greater than zero.")
    .ValidateOnStart();
builder.Services.AddHostedService<DeviceHeartbeatMonitor>();

builder.Services.AddSingleton<
    IOutboxMessagePublisher,
    MqttOutboxMessagePublisher>();

builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
        options.PayloadSerializerOptions.Converters.Add(
            new JsonStringEnumConverter()));

builder.Services.AddSingleton<
    IDashboardEventPublisher,
    DashboardEventPublisher>();

builder.Services.AddOpenApi();

var app = builder.Build();


app.UseInfrastructure();
// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors("DashboardClient");
app.UseAuthorization();

app.MapCarter();
app.MapHub<DashboardHub>("/hubs/dashboard");

app.Run();
