using FailSafeWeatherMonitor.Data;
using FailSafeWeatherMonitor.Models;

namespace FailSafeWeatherMonitor.Services;

public class WeatherStatsService
{
    private readonly AppDbContext _context;

    public WeatherStatsService(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>Returnerar en sorterad lista med alla unika mätstationsnamn.</summary>
    public List<string> GetAllStations()
    {
        return _context.WeatherDataPoints
            .Select(w => w.StationName)
            .Distinct()
            .OrderBy(s => s)
            .ToList();
    }

    /// <summary>Returnerar alla mätningar för en station, sorterade efter tid.</summary>
    public List<WeatherDataPoint> GetMeasurements(string stationName)
    {
        return _context.WeatherDataPoints
            .Where(w => w.StationName == stationName)
            .OrderBy(w => w.Timestamp)
            .ToList();
    }

    /// <summary>Beräknar max-, min- och genomsnittlig temperatur via LINQ.</summary>
    public (double max, double min, double avg) GetTemperatureStats(string stationName)
    {
        var temps = _context.WeatherDataPoints
            .Where(w => w.StationName == stationName)
            .Select(w => w.Temperature)
            .ToList();

        return (temps.Max(), temps.Min(), temps.Average());
    }
}
