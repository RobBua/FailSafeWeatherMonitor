using System.Globalization;
using FailSafeWeatherMonitor.Data;
using FailSafeWeatherMonitor.Models;

namespace FailSafeWeatherMonitor.Services;

/// <summary>
/// Läser in historisk mätdata från en CSV-fil, validerar varje rad defensivt
/// och sparar giltiga rader i databasen. Korrupta rader loggas i bad_data.log.
/// </summary>
public class CsvImportService
{
    private readonly AppDbContext _context;
    public const string BadDataLogPath = "bad_data.log";

    // Rimlighetsgränser (extrema mätfel förkastas)
    private const double MinTemperature = -50.0;
    private const double MaxTemperature =  60.0;
    private const double MinHumidity    =   0.0;
    private const double MaxHumidity    = 100.0;

    // Kolumnindex – bestäms utifrån rubrikraden så att kolumnordningen i filen inte spelar roll
    private int _stationIdx = 0, _timeIdx = 1, _tempIdx = 2, _humIdx = 3;
    private int _expectedFieldCount = 4;

    public CsvImportService(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Importerar CSV-filen. Returnerar (importerade, förkastade, dubbletter).
    /// </summary>
    public (int imported, int rejected, int duplicates) ImportFromCsv(string filePath)
    {
        int imported = 0, rejected = 0, duplicates = 0;
        var badLines = new List<string>();

        try
        {
            // Rensa/skriv över loggfilen så att endast senaste importens fel loggas
            File.WriteAllText(BadDataLogPath, string.Empty);

            var lines = File.ReadAllLines(filePath);
            if (lines.Length == 0)
                return (0, 0, 0);

            ReadHeader(lines[0]);

            // Håller koll på nycklar i den aktuella importen (dubbletter inom samma fil)
            var seenInThisImport = new HashSet<(string, DateTime)>();

            for (int i = 1; i < lines.Length; i++)
            {
                string rawLine = lines[i];

                if (string.IsNullOrWhiteSpace(rawLine))
                    continue;

                if (!TryParseLine(rawLine, out WeatherDataPoint? dataPoint) || dataPoint is null)
                {
                    badLines.Add(rawLine); // Den RÅA raden loggas exakt som i filen
                    rejected++;
                    continue;
                }

                // Dubblettkontroll – mot databasen och mot redan inlästa rader i denna import
                var key = (dataPoint.StationName, dataPoint.Timestamp);
                bool existsInDb = _context.WeatherDataPoints
                    .Any(w => w.StationName == dataPoint.StationName
                           && w.Timestamp   == dataPoint.Timestamp);

                if (existsInDb || !seenInThisImport.Add(key))
                {
                    duplicates++;
                    continue;
                }

                _context.WeatherDataPoints.Add(dataPoint);
                imported++;
            }

            _context.SaveChanges();
            File.WriteAllLines(BadDataLogPath, badLines);
        }
        catch (IOException ex)
        {
            Console.WriteLine($"[FEL] Kunde inte läsa/skriva fil: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.WriteLine($"[FEL] Saknar behörighet till filen: {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[FEL] Oväntat fel vid import: {ex.Message}");
        }

        return (imported, rejected, duplicates);
    }

    /// <summary>
    /// Läser rubrikraden och letar upp vilken kolumn som innehåller vad.
    /// Hittas inga kända rubriker används standardordningen Station, Tid, Temp, Fukt.
    /// </summary>
    private void ReadHeader(string headerLine)
    {
        var headers = headerLine.Split(',')
            .Select(h => h.Trim().Trim('"').ToLowerInvariant())
            .ToArray();

        _expectedFieldCount = headers.Length;

        for (int i = 0; i < headers.Length; i++)
        {
            string h = headers[i];
            if (h.Contains("station") || h.Contains("name") || h.Contains("location"))
                _stationIdx = i;
            else if (h.Contains("time") || h.Contains("date") || h.Contains("tid") || h.Contains("datum"))
                _timeIdx = i;
            else if (h.Contains("temp"))
                _tempIdx = i;
            else if (h.Contains("hum") || h.Contains("fukt"))
                _humIdx = i;
        }
    }

    /// <summary>
    /// Försöker tolka en rad defensivt med TryParse + rimlighetskontroller.
    /// </summary>
    private bool TryParseLine(string line, out WeatherDataPoint? dataPoint)
    {
        dataPoint = null;

        var fields = line.Split(',');

        // Fel antal fält = saknade fält eller komma som decimaltecken (t.ex. "21,5")
        if (fields.Length != _expectedFieldCount)
            return false;

        // Station
        string stationName = fields[_stationIdx].Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(stationName))
            return false;

        // Tidstämpel
        string tsRaw = fields[_timeIdx].Trim().Trim('"');
        if (!DateTime.TryParse(tsRaw, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime timestamp))
            return false;

        // Temperatur
        string tempRaw = fields[_tempIdx].Trim().Trim('"');
        if (!double.TryParse(tempRaw, NumberStyles.Float,
                CultureInfo.InvariantCulture, out double temperature))
            return false;

        if (double.IsNaN(temperature) || temperature < MinTemperature || temperature > MaxTemperature)
            return false;

        // Luftfuktighet
        string humRaw = fields[_humIdx].Trim().Trim('"');
        if (!double.TryParse(humRaw, NumberStyles.Float,
                CultureInfo.InvariantCulture, out double humidity))
            return false;

        if (double.IsNaN(humidity) || humidity < MinHumidity || humidity > MaxHumidity)
            return false;

        dataPoint = new WeatherDataPoint
        {
            StationName = stationName,
            Timestamp   = timestamp,
            Temperature = temperature,
            Humidity    = humidity,
            DataSource  = "CSV-File"
        };

        return true;
    }
}
