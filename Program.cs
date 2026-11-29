using FailSafeWeatherMonitor.Data;
using FailSafeWeatherMonitor.Services;
using Microsoft.EntityFrameworkCore;
using Spectre.Console;

namespace FailSafeWeatherMonitor;

class Program
{
    static void Main(string[] args)
    {
        // ── Databasinit: tillämpa migrationer automatiskt vid start ──────────
        using var context = new AppDbContext();
        context.Database.Migrate();

        // ── Välkomsthuvud ─────────────────────────────────────────────────────
        RitaRubrik();

        bool running = true;
        while (running)
        {
            var val = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold yellow]Välj ett alternativ:[/]")
                    .HighlightStyle(new Style(Color.Cyan1))
                    .AddChoices(
                        "1. Importera historisk data från CSV-fil",
                        "2. Hämta live-data från API (Open-Meteo)",
                        "3. Visa väderstatistik",
                        "4. Avsluta"));

            AnsiConsole.WriteLine();

            switch (val)
            {
                case "1. Importera historisk data från CSV-fil":
                    ImporteraCsv(context);
                    break;

                case "2. Hämta live-data från API (Open-Meteo)":
                    HämtaApi(context);
                    break;

                case "3. Visa väderstatistik":
                    VisaStatistik(context);
                    break;

                case "4. Avsluta":
                    running = false;
                    AnsiConsole.MarkupLine("[bold red]Avslutar FailSafe WeatherMonitor. Hejdå![/]");
                    break;
            }

            if (running)
            {
                AnsiConsole.WriteLine();
                AnsiConsole.MarkupLine("[grey italic]Tryck på valfri tangent för att återgå till menyn...[/]");
                Console.ReadKey(intercept: true);
                AnsiConsole.Clear();
                RitaRubrik();
            }
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  Menyalternativ 1 – Importera CSV
    // ══════════════════════════════════════════════════════════════════════════
    static void ImporteraCsv(AppDbContext context)
    {
        string filePath = AnsiConsole.Prompt(
            new TextPrompt<string>("Ange sökvägen till CSV-filen:")
                .DefaultValue("weather_data.csv"));

        if (!File.Exists(filePath))
        {
            AnsiConsole.MarkupLine($"[bold red]Filen '{Markup.Escape(filePath)}' hittades inte.[/]");
            return;
        }

        int imported = 0, rejected = 0, duplicates = 0;

        AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .SpinnerStyle(Style.Parse("cyan"))
            .Start("Importerar och validerar CSV-data...", _ =>
            {
                var service = new CsvImportService(context);
                (imported, rejected, duplicates) = service.ImportFromCsv(filePath);
            });

        // Resultatpanel
        AnsiConsole.Write(new Rule("[bold cyan]Importresultat[/]"));
        AnsiConsole.MarkupLine($"  [green]✅ Importerade rader : {imported}[/]");
        AnsiConsole.MarkupLine($"  [red]❌ Förkastade rader  : {rejected}[/]");
        AnsiConsole.MarkupLine($"  [yellow]⏭ Dubbletter (ej sparade): {duplicates}[/]");
        AnsiConsole.MarkupLine($"[bold]{imported} rader importerade, {rejected} rader förkastade på grund av fel.[/]");
        AnsiConsole.MarkupLine($"  [grey]📄 Felaktiga rader loggade till: bad_data.log[/]");
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  Menyalternativ 2 – Hämta API-data
    // ══════════════════════════════════════════════════════════════════════════
    static void HämtaApi(AppDbContext context)
    {
        Models.WeatherDataPoint? result = null;

        AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots)
            .SpinnerStyle(Style.Parse("cyan"))
            .Start("Anropar Open-Meteo API...", _ =>
            {
                var service = new ApiService(context);
                result = service.FetchAndSave();
            });

        if (result is null)
        {
            AnsiConsole.MarkupLine(
                "[yellow]⚠ Ingen ny data sparades " +
                "(nätverksfel, parsningsfel eller dubblett i databasen).[/]");
            return;
        }

        var tabell = new Table()
            .Title("[bold cyan]Live-data från Open-Meteo – Göteborg[/]")
            .Border(TableBorder.Rounded)
            .AddColumn("[bold]Fält[/]")
            .AddColumn("[bold]Värde[/]");

        tabell.AddRow("Mätstation",    Markup.Escape(result.StationName));
        tabell.AddRow("Tidstämpel",    result.Timestamp.ToString("yyyy-MM-dd HH:mm"));
        tabell.AddRow("Temperatur",    $"[red]{result.Temperature:F1} °C[/]");
        tabell.AddRow("Luftfuktighet", $"[blue]{result.Humidity:F0} %[/]");
        tabell.AddRow("Källa",         result.DataSource);

        AnsiConsole.Write(tabell);
        AnsiConsole.MarkupLine("[bold green]✅ Data sparad i databasen![/]");
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  Menyalternativ 3 – Statistik
    // ══════════════════════════════════════════════════════════════════════════
    static void VisaStatistik(AppDbContext context)
    {
        var statsService = new WeatherStatsService(context);
        var stationer    = statsService.GetAllStations();

        if (stationer.Count == 0)
        {
            AnsiConsole.MarkupLine(
                "[yellow]⚠ Inga mätstationer i databasen ännu. " +
                "Importera data via alternativ 1 eller 2 först.[/]");
            return;
        }

        // Visa lista över alla unika mätstationer
        var stationTabell = new Table()
            .Title("[bold cyan]Lagrade mätstationer[/]")
            .Border(TableBorder.Rounded)
            .AddColumn("[bold]#[/]")
            .AddColumn("[bold]Mätstation[/]");

        for (int i = 0; i < stationer.Count; i++)
            stationTabell.AddRow((i + 1).ToString(), Markup.Escape(stationer[i]));

        AnsiConsole.Write(stationTabell);
        AnsiConsole.WriteLine();

        // Låt användaren välja station
        string valdStation = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold yellow]Välj mätstation:[/]")
                .HighlightStyle(new Style(Color.Cyan1))
                .AddChoices(stationer));

        var mätningar = statsService.GetMeasurements(valdStation);

        if (mätningar.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]Inga mätningar för den valda stationen.[/]");
            return;
        }

        var (maxT, minT, avgT) = statsService.GetTemperatureStats(valdStation);

        // Statistikpanel
        AnsiConsole.Write(new Rule($"[bold cyan]Statistik – {Markup.Escape(valdStation)}[/]"));
        AnsiConsole.Write(new Panel(
            new Markup(
                $"[bold]Antal mätningar:[/]       {mätningar.Count}\n" +
                $"[bold]Högsta temperatur:[/]  [red]{maxT:F1} °C[/]\n" +
                $"[bold]Lägsta temperatur:[/]  [blue]{minT:F1} °C[/]\n" +
                $"[bold]Medeltemperatur:[/]    [green]{avgT:F1} °C[/]"))
            { Header = new PanelHeader("📊 Sammanfattning"), Border = BoxBorder.Rounded });

        AnsiConsole.WriteLine();

        // Mätningstabell – alla mätningar sorterade efter tidstämpel
        var tabell = new Table()
            .Title($"[bold]Alla mätningar ({mätningar.Count} st, sorterade efter tid)[/]")
            .Border(TableBorder.Rounded)
            .AddColumn("[bold]Tidstämpel[/]")
            .AddColumn("[bold]Temp (°C)[/]")
            .AddColumn("[bold]Fuktighet (%)[/]")
            .AddColumn("[bold]Källa[/]");

        foreach (var m in mätningar)
        {
            tabell.AddRow(
                m.Timestamp.ToString("yyyy-MM-dd HH:mm"),
                $"{m.Temperature:F1}",
                $"{m.Humidity:F0}",
                m.DataSource);
        }

        AnsiConsole.Write(tabell);
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  Hjälpmetod – rita rubrik
    // ══════════════════════════════════════════════════════════════════════════
    static void RitaRubrik()
    {
        AnsiConsole.Write(
            new FigletText("WeatherMonitor")
                .Centered()
                .Color(Color.Cyan1));

        AnsiConsole.Write(
            new Rule("[bold grey]FailSafe IT – Internt administrationsverktyg[/]"));

        AnsiConsole.WriteLine();
    }
}
