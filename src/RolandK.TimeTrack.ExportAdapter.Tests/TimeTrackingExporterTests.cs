using System.Text.Json;
using Google.Protobuf;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RolandK.RemoteFileStorage;
using RolandK.TimeTrack.Application.Models;
using RolandK.TimeTrack.ExportAdapter.ExportModel;
using Xunit;
using Protobuf = RolandK.TimeTrack.Export;

namespace RolandK.TimeTrack.ExportAdapter.Tests;

[Trait("Category", "NoDependencies")]
public class TimeTrackingExporterTests
{
    [Theory]
    [InlineData("export.json", "export.pb")]
    [InlineData("export", "export.pb")]
    public async Task Exports_matching_json_and_protobuf_to_the_same_store(string jsonFileName, string protobufFileName)
    {
        var directory = Directory.CreateTempSubdirectory("timetrack-export-");
        try
        {
            var exporter = new TimeTrackingExporter(
                NullLogger<TimeTrackingExporter>.Instance,
                Options.Create(new ExportAdapterOptions
                {
                    ExportFileName = jsonFileName,
                    ExportFileDataStore = new FileDataStoreOptions
                    {
                        Type = FileDataStoreType.FileSystem,
                        FileSystemRootPath = directory.FullName
                    }
                }),
                TimeProvider.System);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var days = new[]
            {
                new TimeTrackingDay(today, TimeTrackingDayType.WorkingDay,
                [
                    new TimeTrackingEntry(new TimeTrackingTopicReference("Category", "Topic"),
                        2.5, 1.25, 1.5, TimeTrackingEntryType.Training, "Description")
                ]),
                new TimeTrackingDay(today.AddDays(-1), TimeTrackingDayType.Holiday, []),
                new TimeTrackingDay(today.AddDays(1), TimeTrackingDayType.WorkingDay, [])
            };

            await exporter.ExportAsync(days, TestContext.Current.CancellationToken);

            var json = JsonSerializer.Deserialize<ExportData>(
                await File.ReadAllTextAsync(Path.Combine(directory.FullName, jsonFileName), TestContext.Current.CancellationToken),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(json);
            var protobuf = Protobuf.ExportDaten.Parser.ParseFrom(
                await File.ReadAllBytesAsync(Path.Combine(directory.FullName, protobufFileName), TestContext.Current.CancellationToken));
            Assert.Equal(json.Version, protobuf.Version);
            Assert.Equal(json.ExportZeitstempel, protobuf.ExportZeitstempel.ToDateTimeOffset());
            Assert.Equal(2, json.Rows.Count);
            Assert.Equal(json.Rows.Count, protobuf.Zeilen.Count);
            for (var index = 0; index < json.Rows.Count; index++)
            {
                var jsonRow = json.Rows[index];
                var protobufRow = protobuf.Zeilen[index];
                Assert.Equal(jsonRow.Kategorie, protobufRow.Kategorie);
                Assert.Equal(jsonRow.Thema, protobufRow.Thema);
                var date = DateOnly.ParseExact(jsonRow.Datum, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                Assert.Equal(date.Year, protobufRow.Datum.Jahr);
                Assert.Equal(date.Month, protobufRow.Datum.Monat);
                Assert.Equal(date.Day, protobufRow.Datum.Tag);
                Assert.Equal(index == 0 ? Protobuf.TagTyp.Arbeitstag : Protobuf.TagTyp.Urlaub, protobufRow.TagTyp);
                Assert.Equal(jsonRow.ZeilenTyp, protobufRow.ZeilenTyp);
                Assert.Equal(jsonRow.Zeitaufwand, protobufRow.Zeitaufwand);
                Assert.Equal(jsonRow.Abgerechnet, protobufRow.Abgerechnet);
                Assert.Equal(jsonRow.BillingMultiplier, protobufRow.Abrechnungsmultiplikator);
                Assert.Equal(jsonRow.Kommentar, protobufRow.Kommentar);
            }

            await exporter.ExportAsync([], TestContext.Current.CancellationToken);

            var updatedProtobuf = Protobuf.ExportDaten.Parser.ParseFrom(
                await File.ReadAllBytesAsync(Path.Combine(directory.FullName, protobufFileName), TestContext.Current.CancellationToken));
            Assert.Empty(updatedProtobuf.Zeilen);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(null, "Topic", "Description")]
    [InlineData("Category", null, "Description")]
    [InlineData("Category", "Topic", null)]
    [InlineData(null, null, null)]
    public async Task Exports_null_strings_as_protobuf_defaults(string? category, string? topic, string? description)
    {
        var directory = Directory.CreateTempSubdirectory("timetrack-export-");
        try
        {
            var exporter = new TimeTrackingExporter(
                NullLogger<TimeTrackingExporter>.Instance,
                Options.Create(new ExportAdapterOptions
                {
                    ExportFileName = "export.json",
                    ExportFileDataStore = new FileDataStoreOptions
                    {
                        Type = FileDataStoreType.FileSystem,
                        FileSystemRootPath = directory.FullName
                    }
                }),
                TimeProvider.System);
            var day = new TimeTrackingDay(
                DateOnly.FromDateTime(DateTime.UtcNow),
                TimeTrackingDayType.WorkingDay,
                [new TimeTrackingEntry(new TimeTrackingTopicReference(category!, topic!), 2.5,
                    description: description!)]);

            await exporter.ExportAsync([day], TestContext.Current.CancellationToken);

            var json = JsonSerializer.Deserialize<ExportData>(
                await File.ReadAllTextAsync(Path.Combine(directory.FullName, "export.json"), TestContext.Current.CancellationToken),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.NotNull(json);
            var jsonRow = Assert.Single(json.Rows);
            Assert.Equal(category, jsonRow.Kategorie);
            Assert.Equal(topic, jsonRow.Thema);
            Assert.Equal(description, jsonRow.Kommentar);
            var protobuf = Protobuf.ExportDaten.Parser.ParseFrom(
                await File.ReadAllBytesAsync(Path.Combine(directory.FullName, "export.pb"), TestContext.Current.CancellationToken));
            var protobufRow = Assert.Single(protobuf.Zeilen);
            Assert.Equal(category ?? "", protobufRow.Kategorie);
            Assert.Equal(topic ?? "", protobufRow.Thema);
            Assert.Equal(description ?? "", protobufRow.Kommentar);
            Assert.Equal(2.5, protobufRow.Zeitaufwand);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(TimeTrackingDayType.WorkingDay, Protobuf.TagTyp.Arbeitstag)]
    [InlineData(TimeTrackingDayType.OwnEducation, Protobuf.TagTyp.EigeneFortbildung)]
    [InlineData(TimeTrackingDayType.PublicHoliday, Protobuf.TagTyp.Feiertag)]
    [InlineData(TimeTrackingDayType.Ill, Protobuf.TagTyp.Krank)]
    [InlineData(TimeTrackingDayType.Training, Protobuf.TagTyp.Schulung)]
    [InlineData(TimeTrackingDayType.TrainingPreparation, Protobuf.TagTyp.Schulungsvorbereitung)]
    [InlineData(TimeTrackingDayType.Holiday, Protobuf.TagTyp.Urlaub)]
    [InlineData(TimeTrackingDayType.CompensatoryTimeOff, Protobuf.TagTyp.Zeitausgleich)]
    [InlineData(TimeTrackingDayType.Weekend, Protobuf.TagTyp.Wochenende)]
    public async Task Exports_day_type_and_numeric_date(TimeTrackingDayType dayType, Protobuf.TagTyp expectedType)
    {
        var directory = Directory.CreateTempSubdirectory("timetrack-export-");
        try
        {
            var exporter = new TimeTrackingExporter(
                NullLogger<TimeTrackingExporter>.Instance,
                Options.Create(new ExportAdapterOptions
                {
                    ExportFileName = "export.json",
                    ExportFileDataStore = new FileDataStoreOptions
                    {
                        Type = FileDataStoreType.FileSystem,
                        FileSystemRootPath = directory.FullName
                    }
                }),
                TimeProvider.System);

            await exporter.ExportAsync(
                [new TimeTrackingDay(new DateOnly(2024, 2, 29), dayType, [])],
                TestContext.Current.CancellationToken);

            var protobuf = Protobuf.ExportDaten.Parser.ParseFrom(
                await File.ReadAllBytesAsync(Path.Combine(directory.FullName, "export.pb"), TestContext.Current.CancellationToken));
            var row = Assert.Single(protobuf.Zeilen);
            Assert.Equal(expectedType, row.TagTyp);
            Assert.Equal(2024, row.Datum.Jahr);
            Assert.Equal(2, row.Datum.Monat);
            Assert.Equal(29, row.Datum.Tag);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
