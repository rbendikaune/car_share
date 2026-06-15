using MassTransit;
using Microsoft.EntityFrameworkCore;
using Pelitar.CarShare.Contracts;
using Pelitar.CarShare.Fleet.Data;
using Pelitar.CarShare.Fleet.Domain;
using Pelitar.CarShare.Infrastructure;
using Pelitar.CarShare.SharedKernel;

namespace Pelitar.CarShare.Fleet.Features.Vehicles;

public sealed record RegisterVehicleRequest(string HubId, string Category, string RegistrationPlate);
public sealed record VehicleResponse(Guid Id, string HubId, string Category, string RegistrationPlate, string Status);

public static class VehiclesEndpoints
{
    public static IEndpointRouteBuilder MapVehicles(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/vehicles").RequireAuthorization();

        group.MapGet("/", async (FleetDbContext db, CancellationToken ct) =>
        {
            var vehicles = await db.Vehicles
                .OrderBy(v => v.RegistrationPlate)
                .Select(v => new VehicleResponse(v.Id, v.HubId, v.Category, v.RegistrationPlate, v.Status.ToString()))
                .ToListAsync(ct);
            return Results.Ok(vehicles);
        });

        group.MapPost("/", async (
            RegisterVehicleRequest request,
            FleetDbContext db,
            IPublishEndpoint publishEndpoint,
            IClock clock,
            CancellationToken ct) =>
        {
            // Business span so the registration is a first-class node in the trace.
            using var activity = PlatformConstants.ActivitySource.StartActivity("fleet.register-vehicle");
            activity?.SetTag("vehicle.hub", request.HubId);
            activity?.SetTag("vehicle.category", request.Category);

            var vehicle = new Vehicle(Guid.NewGuid(), request.HubId, request.Category, request.RegistrationPlate, clock.UtcNow);
            db.Vehicles.Add(vehicle);

            // Published via the EF transactional outbox: guaranteed-publish after commit.
            await publishEndpoint.Publish(new VehicleRegistered
            {
                VehicleId = vehicle.Id,
                HubId = vehicle.HubId,
                Category = vehicle.Category,
                RegistrationPlate = vehicle.RegistrationPlate,
                RegisteredAt = vehicle.RegisteredAt,
            }, ct);

            await db.SaveChangesAsync(ct);

            var response = new VehicleResponse(vehicle.Id, vehicle.HubId, vehicle.Category, vehicle.RegistrationPlate, vehicle.Status.ToString());
            return Results.Created($"/vehicles/{vehicle.Id}", response);
        });

        return app;
    }
}
