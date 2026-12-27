using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RolandK.RemoteFileStorage;
using RolandK.TimeTrack.Application.Models;
using RolandK.TimeTrack.Application.Ports;
using RolandK.TimeTrack.ExportAdapter.ExportModel;
using Protobuf = RolandK.TimeTrack.Export;

namespace RolandK.TimeTrack.ExportAdapter;



public class TimeTrackingExporter : ITimeTrackingExporter
{
    // Export versions
    //  1.0.0 -> Initial
    //  2.0.0 -> Added export datetime + metadata in an surrounding object
    //  2.1.0 -> Added BillingModifier
    private const string EXPORT_VERSION = "2.1.0.0";
    
    private readonly ILogger _logger;
    private readonly IOptions<ExportAdapterOptions> _options;
    private readonly TimeProvider _timeProvider;
    
    public TimeTrackingExporter(
        ILogger<TimeTrackingExporter> logger,
        IOptions<ExportAdapterOptions> options,
        TimeProvider timeProvider)
    {
        _logger = logger;
        _options = options;
        _timeProvider = timeProvider;
    }
    
    public async Task ExportAsync(
        IReadOnlyList<TimeTrackingDay> days, 
        CancellationToken cancellationToken)
    {
        if (!TryCreateFileDataStore(out var exportDataStore, out var exportFileName))
        {
            _logger.LogError("Unable to export time tracking data: Invalid FileStorage configuration!");
            return;
        }

        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().DateTime);
        
        var expectedRowCount = CalculateExportRowCount(days, today);
        var exportRows = TimeTrackingDataMapper.MapData(days, today, expectedRowCount);
        _logger.LogInformation("Start exporting {RowCount} rows time tracking data", exportRows.Count);

        var exportData = new ExportData(
            EXPORT_VERSION,
            DateTimeOffset.UtcNow,
            exportRows);
        
        await ExportJsonAsync(
            exportFileName,
            exportDataStore,
            exportData,
            cancellationToken);

        var protobufFileName = Path.ChangeExtension(exportFileName, ".pb");

        await ExportProtobufAsync(
            protobufFileName,
            exportDataStore,
            exportData,
            cancellationToken);
        
        _logger.LogInformation("Export of {RowCount} rows time tracking data completed successfully", exportRows.Count);
    }

    private bool TryCreateFileDataStore(out IFileDataStore exportDataStore, out string exportFileName)
    {
        if ((!string.IsNullOrEmpty(_options.Value.ExportFileName)) &&
            (_options.Value.ExportFileDataStore != null))
        {
            exportDataStore = FileDataStoreFactory.FromOptions(
                _options.Value.ExportFileDataStore);
            exportFileName = _options.Value.ExportFileName;
            return true;
        }
        else
        {
            exportDataStore = null!;
            exportFileName = string.Empty;
        }

        return false;
    }

    private int CalculateExportRowCount(IReadOnlyList<TimeTrackingDay> days, DateOnly today)
    {
        var rowCount = 0;
        foreach (var actDay in days)
        {
            if ((actDay.Date > today) &&
                (actDay.Entries.Count == 0))
            {
                // We do not export future days if there is no data for them
                continue;
            }
            
            foreach (var actEntry in actDay.Entries)
            {
                rowCount++;
            }
        }
        return rowCount;
    }

    private async Task ExportJsonAsync(
        string exportFileName,
        IFileDataStore exportFileStorage,
        ExportData exportData,
        CancellationToken cancellationToken)
    {
        var serializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        serializerOptions.WriteIndented = _options.Value.WriteIndentedJson;
        serializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWriting;
        
        await using var uploadUtil = await exportFileStorage.UploadFileAsync(
            exportFileName, cancellationToken);
        await JsonSerializer.SerializeAsync(
            uploadUtil.OutStream, 
            exportData,
            serializerOptions, 
            cancellationToken);
        await uploadUtil.CompleteUploadAsync(cancellationToken);
    }

    private static async Task ExportProtobufAsync(
        string exportFileName,
        IFileDataStore exportFileStorage,
        ExportData exportData,
        CancellationToken cancellationToken)
    {
        var protobufData = new Protobuf.ExportDaten
        {
            Version = exportData.Version,
            ExportZeitstempel = Timestamp.FromDateTimeOffset(exportData.ExportZeitstempel)
        };
        foreach (var row in exportData.Rows)
        {
            var date = DateOnly.ParseExact(row.Datum, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            // Legacy data can contain null strings; proto3 strings use empty as their default.
            protobufData.Zeilen.Add(new Protobuf.ExportDatenZeile
            {
                Kategorie = row.Kategorie ?? string.Empty,
                Thema = row.Thema ?? string.Empty,
                Datum = new Protobuf.Datum { Jahr = date.Year, Monat = date.Month, Tag = date.Day },
                TagTyp = row.TagTyp switch
                {
                    "" => Protobuf.TagTyp.Arbeitstag,
                    "BT" => Protobuf.TagTyp.EigeneFortbildung,
                    "FT" => Protobuf.TagTyp.Feiertag,
                    "KT" => Protobuf.TagTyp.Krank,
                    "ST" => Protobuf.TagTyp.Schulung,
                    "SV" => Protobuf.TagTyp.Schulungsvorbereitung,
                    "UT" => Protobuf.TagTyp.Urlaub,
                    "ZA" => Protobuf.TagTyp.Zeitausgleich,
                    "WE" => Protobuf.TagTyp.Wochenende,
                    _ => throw new InvalidOperationException($"Unknown export day type: {row.TagTyp}")
                },
                ZeilenTyp = row.ZeilenTyp,
                Zeitaufwand = row.Zeitaufwand,
                Abgerechnet = row.Abgerechnet,
                Abrechnungsmultiplikator = row.BillingMultiplier,
                Kommentar = row.Kommentar ?? string.Empty
            });
        }

        await using var uploadUtil = await exportFileStorage.UploadFileAsync(
            exportFileName, cancellationToken);
        await uploadUtil.OutStream.WriteAsync(protobufData.ToByteArray(), cancellationToken);
        await uploadUtil.CompleteUploadAsync(cancellationToken);
    }
}