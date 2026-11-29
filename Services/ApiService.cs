using System.Text.Json;
using FailSafeWeatherMonitor.Data;
using FailSafeWeatherMonitor.Models;

namespace FailSafeWeatherMonitor.Services;

public class ApiService
{
    private readonly AppDbContext _context;

    // Open-Meteo – Göteborg, timvisa temperatur + luftfuktighet
    private const string ApiUrl =
        "https://api.open-meteo.com/v1/forecast" +
        "?latitude=57.6832&longitude=11.9511" +
        "&hourly=temperature_2m,relative_humidity_2m" +
        "&timezone=auto";

    private const string StationName = "Göteborg-Centrum (Open-Meteo)";

    public ApiService(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Hämtar aktuell väderdata från Open-Meteo och sparar i databasen.
    /// Returnerar den sparade datapunkten, eller null vid fel/dubblett.
    /// </summary>
    public WeatherDataPoint? FetchAndSave()
    {
        try
        {
            using var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(30);

            // Synkront anrop (G-nivå: inga async/await)
            string json = client.GetStringAsync(ApiUrl).GetAwaiter().GetResult();

            using var doc = JsonDocument.Parse(json);
            var root    = doc.RootElement;
            var hourly  = root.GetProperty("hourly");
            var times   = hourly.GetProperty("time");
            var temps   = hourly.GetProperty("temperature_2m");
            var humids  = hourly.GetProperty("relative_humidity_2m");

            // Hitta index för nuvarande timme
            string currentHourStr = DateTime.Now.ToString("yyyy-MM-ddTHH:00");
            int index = 0;

            for (int i = 0; i < times.GetArrayLength(); i++)
            {
                if (times[i].GetString() == currentHourStr)
                {
                    index = i;
                    break;
                }
            }

            var timestamp   = DateTime.Parse(times[index].GetString()!);
            double tempVal  = temps[index].GetDouble();
            double humidVal = humids[index].GetDouble();

            // Dubblettskydd
            bool alreadyExists = _context.WeatherDataPoints
                .Any(w => w.StationName == StationName
                       && w.Timestamp   == timestamp);

            if (alreadyExists)
                return null;

            var dataPoint = new WeatherDataPoint
            {
                StationName = StationName,
                Timestamp   = timestamp,
                Temperature = tempVal,
                Humidity    = humidVal,
                DataSource  = "API"
            };

            _context.WeatherDataPoints.Add(dataPoint);
            _context.SaveChanges();

            return dataPoint;
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"[NÄTVERKSFEL] Kunde inte nå Open-Meteo: {ex.Message}");
            return null;
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"[PARSNINGSFEL] Oväntat API-svar: {ex.Message}");
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FEL] Oväntat fel vid API-anrop: {ex.Message}");
            return null;
        }
    }
}
