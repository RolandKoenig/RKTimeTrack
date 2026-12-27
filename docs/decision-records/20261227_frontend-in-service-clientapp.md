# Keep the frontend in the ClientApp folder of the Service project
## Context
The Vue.js frontend lives in `src/RolandK.TimeTrack.Service/ClientApp`. The question was whether to move it
into its own project folder with a JavaScript project file (`.esproj`, `Microsoft.VisualStudio.JavaScript.Sdk`).

Arguments for an own `.esproj` project:
 - Clearer structure: the frontend would show up as its own project in the solution
 - The npm build logic would move out of `RolandK.TimeTrack.Service.csproj`
 - Better integration in Visual Studio (npm scripts, debugging, Vitest in Test Explorer)

Arguments against it:
 - Development takes place with Rider / dotnet CLI on macOS, Visual Studio plays no role.
   The `.esproj` SDK is primarily built for Visual Studio, support in Rider is limited.
 - Many places depend on the current location and would have to be changed:
   - `Dockerfile` (copies `package.json` / `package-lock.json` and runs `npm ci` in `ClientApp`)
   - `vite.config.ts` (imports `../appsettings.Development.json` for proxy and port configuration)
   - SpaProxy settings and the `PublishRunVite` target in `RolandK.TimeTrack.Service.csproj`
   - `RolandK.TimeTrack.Service.Tests.csproj` (links `ClientApp/dist` as `wwwroot`)
   - `swagger.generate.ps1`, `AGENTS.md`
 - The real pain point of the current setup (`npm install` and `npm run build` run on every `dotnet build`)
   is not solved by an `.esproj`, it can be fixed directly in the existing `.csproj`.

## Decision
The frontend stays in `src/RolandK.TimeTrack.Service/ClientApp`. No `.esproj` project is introduced.

## Status
Accepted (incremental npm build not yet implemented)

## Consequences
 - No changes to Dockerfile, test projects, Vite configuration and scripts needed
 - The frontend remains technically part of the Service project, the separation is only by folder
 - The `.csproj` of the Service project keeps the MSBuild logic for building and publishing the frontend
 - If Visual Studio becomes relevant in the future, this decision should be revisited