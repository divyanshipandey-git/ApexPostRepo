namespace ApexPost.Branch.Models;

/// <summary>A latitude and longitude, shown by the coordinates converter as "18.5204° N, 73.8567° E".</summary>
public readonly record struct GeoPoint(double Latitude, double Longitude);
