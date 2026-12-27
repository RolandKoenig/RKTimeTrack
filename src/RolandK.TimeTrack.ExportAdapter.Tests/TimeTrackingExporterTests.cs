using System.Text.Json;
using Google.Protobuf;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RolandK.RemoteFileStorage;
using RolandK.TimeTrack.Application.Models;
using RolandK.TimeTrack.ExportAdapter.ExportModel;
using Xunit;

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
            var protobuf = Protobuf.ExportData.Parser.ParseFrom(
                await File.ReadAllBytesAsync(Path.Combine(directory.FullName, protobufFileName), TestContext.Current.CancellationToken));
            Assert.Equal(json.Version, protobuf.Version);
            Assert.Equal(json.ExportZeitstempel, protobuf.ExportZeitstempel.ToDateTimeOffset());
            Assert.Equal(2, json.Rows.Count);
            Assert.Equal(json.Rows.Count, protobuf.Rows.Count);
            for (var index = 0; index < json.Rows.Count; index++)
            {
                var jsonRow = json.Rows[index];
                var protobufRow = protobuf.Rows[index];
                Assert.Equal(jsonRow.Kategorie, protobufRow.Kategorie);
                Assert.Equal(jsonRow.Thema, protobufRow.Thema);
                var date = DateOnly.ParseExact(jsonRow.Datum, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                Assert.Equal(date.Year, protobufRow.Datum.Year);
                Assert.Equal(date.Month, protobufRow.Datum.Month);
                Assert.Equal(date.Day, protobufRow.Datum.Day);
                Assert.Equal(index == 0 ? Protobuf.DayType.WorkingDay : Protobuf.DayType.Holiday, protobufRow.TagTyp);
                Assert.Equal(jsonRow.ZeilenTyp, protobufRow.ZeilenTyp);
                Assert.Equal(jsonRow.Zeitaufwand, protobufRow.Zeitaufwand);
                Assert.Equal(jsonRow.Abgerechnet, protobufRow.Abgerechnet);
                Assert.Equal(jsonRow.BillingMultiplier, protobufRow.BillingMultiplier);
                Assert.Equal(jsonRow.Kommentar, protobufRow.Kommentar);
            }

            await exporter.ExportAsync([], TestContext.Current.CancellationToken);

            var updatedProtobuf = Protobuf.ExportData.Parser.ParseFrom(
                await File.ReadAllBytesAsync(Path.Combine(directory.FullName, protobufFileName), TestContext.Current.CancellationToken));
            Assert.Empty(updatedProtobuf.Rows);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(TimeTrackingDayType.WorkingDay, Protobuf.DayType.WorkingDay)]
    [InlineData(TimeTrackingDayType.OwnEducation, Protobuf.DayType.OwnEducation)]
    [InlineData(TimeTrackingDayType.PublicHoliday, Protobuf.DayType.PublicHoliday)]
    [InlineData(TimeTrackingDayType.Ill, Protobuf.DayType.Ill)]
    [InlineData(TimeTrackingDayType.Training, Protobuf.DayType.Training)]
    [InlineData(TimeTrackingDayType.TrainingPreparation, Protobuf.DayType.TrainingPreparation)]
    [InlineData(TimeTrackingDayType.Holiday, Protobuf.DayType.Holiday)]
    [InlineData(TimeTrackingDayType.CompensatoryTimeOff, Protobuf.DayType.CompensatoryTimeOff)]
    [InlineData(TimeTrackingDayType.Weekend, Protobuf.DayType.Weekend)]
    public async Task Exports_day_type_and_numeric_date(TimeTrackingDayType dayType, Protobuf.DayType expectedType)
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

        var protobuf = Protobuf.ExportData.Parser.ParseFrom(
            await File.ReadAllBytesAsync(Path.Combine(directory.FullName, "export.pb"), TestContext.Current.CancellationToken));
        var row = Assert.Single(protobuf.Rows);
        Assert.Equal(expectedType, row.TagTyp);
        Assert.Equal(2024, row.Datum.Year);
        Assert.Equal(2, row.Datum.Month);
        Assert.Equal(29, row.Datum.Day);
    }
    finally
    {
        directory.Delete(recursive: true);
    }
    }
}
