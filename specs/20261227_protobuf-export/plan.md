# Plan: Protocol Buffers export

## Goal

Each export writes a protobuf file alongside the existing JSON file. Both contain the same
export version, timestamp and mapped rows.

## Current state

- `TimeTrackingExporter` maps the days once and writes JSON using
  `ExportAdapter:ExportFileName` and `ExportAdapter:ExportFileDataStore`.
- The existing mapper determines the rows and filters out empty future days.
- Export storage is provided by `RolandK.RemoteFileStorage`.

## Decisions

- Keep the existing JSON format, configuration and export mapping unchanged.
- Derive the protobuf file name by replacing the configured JSON file name's extension
  with `.pb`: `export.json` produces `export.pb`. If the configured name already ends
  in `.pb`, append `.pb` instead to avoid overwriting the JSON file.
- Define the protobuf contract in a checked-in `.proto` file. Use `Google.Protobuf` for
  serialization and `Grpc.Tools` at build time to generate the C# message types.
- Represent the timestamp as `google.protobuf.Timestamp`, dates as `yyyy-MM-dd` strings
  and hour values as doubles, matching the existing export values.
- Write the files sequentially using the same store and upload completion mechanism.
  Failures propagate; the two uploads are not a transactional operation.

## Steps

1. Add the protobuf dependencies and schema with fields for all export metadata and row
   properties.
2. Map the existing `ExportData` snapshot to the generated protobuf messages and upload
   the serialized bytes to the derived file name after the JSON upload.
3. Document the schema, file naming and storage behavior.
4. Add adapter tests that read both files from a filesystem store, compare every field,
   cover empty and future days, check file name edge cases and verify repeated exports.
   An adapter test is appropriate because the files are not exposed through the UI.
5. Run the export adapter test project and check the new dependencies for known
   vulnerabilities.
