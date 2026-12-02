$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

# Get infos from git
$commitSha = git rev-parse --short HEAD

# Check whether the image exists
skopeo inspect docker://docker.io/rolandk87/rktimetrack:$commitSha
if($LastExitCode){
    throw "The image rolandk87/rktimetrack:$commitSha does not exist!"
}

# Push to Azure Container Apps
az containerapp update -n rolandk-timetrack-prod-app `
                       --resource-group RolandK-TimeTrack-PROD `
                       --image registry.hub.docker.com/rolandk87/rktimetrack:$commitSha