<#
 Runs a SonarQube analysis of the whole solution with coverage (coverlet, OpenCover format).
 Usage:  $env:SONAR_TOKEN = "<token>" ; ./scripts/sonar-scan.ps1  [-Host http://localhost:9000] [-ProjectKey ApexPost]
 The token is read from the environment only; it is never written to a file.
#>
param(
    [string]$HostUrl = "http://localhost:9000",
    [string]$ProjectKey = "ApexPost"
)
$ErrorActionPreference = "Stop"
if (-not $env:SONAR_TOKEN) { throw "Set `$env:SONAR_TOKEN first (SonarQube > My Account > Security)." }

Set-Location (Resolve-Path "$PSScriptRoot/..")
if (-not (Get-Command dotnet-sonarscanner -ErrorAction SilentlyContinue)) {
    dotnet tool install --global dotnet-sonarscanner
}

# Generated code and non-production folders are not analysed or measured.
$exclusions = "**/ApexPost.Client.cs,**/Migrations/**,**/bin/**,**/obj/**,tests/**,**/wwwroot/lib/**"
$coverageExclusions = "$exclusions,tools/**,**/Program.cs"

dotnet sonarscanner begin `
    "/k:$ProjectKey" "/d:sonar.host.url=$HostUrl" "/d:sonar.token=$env:SONAR_TOKEN" `
    "/d:sonar.cs.opencover.reportsPaths=cov/**/coverage.opencover.xml" `
    "/d:sonar.exclusions=$exclusions" "/d:sonar.coverage.exclusions=$coverageExclusions"

dotnet build ApexPost.sln --no-incremental
# One test project at a time: running them in parallel from a real console window once left the unit-test run waiting forever.
foreach ($project in (Get-ChildItem tests -Directory)) {
    dotnet test $project.FullName --no-build --collect:"XPlat Code Coverage" --results-directory cov -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=opencover
}

dotnet sonarscanner end "/d:sonar.token=$env:SONAR_TOKEN"
Write-Host "Done. Open $HostUrl/dashboard?id=$ProjectKey"
