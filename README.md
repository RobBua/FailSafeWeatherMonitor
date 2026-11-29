# FailSafe WeatherMonitor

Konsolapplikation i C# (.NET 8) som samlar in meteorologisk mätdata till en SQL Server-databas med hjälp av **Entity Framework Core (Code First)**. Gränssnittet bygger på **Spectre.Console**.

## Funktioner

| Menyval | Beskrivning |
|---|---|
| 1. Importera historisk data från CSV-fil | Läser `weather_data.csv`, validerar varje rad med `TryParse` och rimlighetskontroller, hoppar över dubbletter och sparar i databasen. Korrupta rader skrivs till `bad_data.log`, som skrivs över vid varje import. |
| 2. Hämta live-data från API | Anropar Open-Meteo (Göteborg) med `HttpClient`, sparar mätvärdet för den aktuella timmen och visar det i en tabell. Nätverksfel fångas med `try-catch`. |
| 3. Visa väderstatistik | Visar alla unika mätstationer, låter användaren välja en station och visar dess mätningar sorterade efter tidstämpel samt högsta, lägsta och genomsnittliga temperatur (LINQ `.Max()`, `.Min()`, `.Average()`). |
| 4. Avsluta | Stänger programmet. |

## Teknik

- **Entitet:** `Models/WeatherDataPoint.cs` med fälten Id, StationName, Timestamp, Temperature, Humidity och DataSource.
- **DbContext:** `Data/AppDbContext.cs` läser anslutningssträngen från `appsettings.json`.
- **Migrationer:** finns i `Migrations/`.
- **Dubblettskydd:** ett UNIQUE-index på (`StationName`, `Timestamp`) och en kontroll med `.Any()` innan varje datapunkt sparas.
- **Synkron kod:** programmet använder vanliga metoder, utan async/await.

## Validering av CSV-rader

En rad förkastas och loggas om den har:

- fel antal fält (saknade fält, eller komma som decimaltecken, t.ex. `21,5`)
- tomt stationsnamn
- ett ogiltigt datum
- text i stället för siffror i temperatur eller luftfuktighet
- en temperatur utanför −50 till 60 °C
- en luftfuktighet utanför 0 till 100 %

## Databas

Applikationen använder `(localdb)\MSSQLLocalDB`. Databasen `FailSafeWeatherDB` skapas automatiskt vid start (`context.Database.Migrate()`). Den kan också skapas manuellt med `dotnet ef database update`.

## Köra programmet

```bash
dotnet restore
dotnet run
```

Datafilen `weather_data.csv` ska ligga i projektets rotmapp.

> **DevSecOps-notis:** `appsettings.json` är incheckad enbart för att underlätta lärarens granskning. I ett skarpt system ska filen ligga i `.gitignore`.
