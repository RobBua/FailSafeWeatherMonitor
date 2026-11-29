using System.ComponentModel.DataAnnotations;

namespace FailSafeWeatherMonitor.Models;

public class WeatherDataPoint
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string StationName { get; set; } = string.Empty;

    public DateTime Timestamp { get; set; }

    public double Temperature { get; set; }

    public double Humidity { get; set; }

    [MaxLength(50)]
    public string DataSource { get; set; } = string.Empty;
}
