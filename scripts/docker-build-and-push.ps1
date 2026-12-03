$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

# Get infos from git
$branchName = git rev-parse --abbrev-ref HEAD
$commitSha = git rev-parse --short HEAD

# Docker tags only allow [A-Za-z0-9_.-], so e.g. 'feature/xyz' becomes 'feature-xyz'
$branchName = $branchName -replace '[^A-Za-z0-9_.-]', '-'

echo "#############"
echo "Branch: $branchName"
echo "Commit SHA: $commitSha"
echo ""

# Get infos regarding .NET SDK and Runtime
$dotnetSdkVersion = (Get-Content ../global.json -Raw | ConvertFrom-Json).sdk.version

echo "#############"
echo "Sdk: $dotnetSdkVersion"
echo ""

# Build and push the image. Generate an SBOM by BuildKit/Syft addiontally
docker buildx build `
             --build-arg DOTNET_SDK_VERSION="$dotnetSdkVersion" `
             -t docker.io/rolandk87/rktimetrack:latest-$branchName `
             -t docker.io/rolandk87/rktimetrack:latest `
             -t docker.io/rolandk87/rktimetrack:$commitSha `
             --platform linux/amd64 `
             --sbom=true `
             --provenance=mode=max `
             --push `
             -f ../src/RolandK.TimeTrack.Service/Dockerfile ../

# Export the SBOM attached to the pushed image
$sbomDirectory = "../sbom"
New-Item -ItemType Directory -Path $sbomDirectory -Force | Out-Null
docker buildx imagetools inspect docker.io/rolandk87/rktimetrack:$commitSha --format "{{ json .SBOM.SPDX }}" `
    | Out-File -FilePath "$sbomDirectory/rktimetrack.spdx.json" -Encoding utf8NoBOM
