namespace ParksolOccupancy.Domain.Enums;

/// <summary>
/// Identifies whether data originated from the Mock provider or a Real Parksol API server.
/// </summary>
public enum ParksolDataSourceMode
{
    Mock = 0,
    Real = 1
}
