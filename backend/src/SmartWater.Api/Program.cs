using System.Text.Json.Serialization;
using Carter;
using MQTTnet;
using SmartWater.Api.BackgroundServices;
using SmartWater.Api.Messaging;
using SmartWater.Application.Extensions;
using SmartWater.Application.Models;
using SmartWater.Infrastructure.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAuthorization();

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

builder.Services.AddSingleton<
    IOutboxMessagePublisher,
    MqttOutboxMessagePublisher>();

builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();


app.MapCarter();

app.Run();
