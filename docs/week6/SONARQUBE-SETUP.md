# SonarQube Community Edition on this PC (Docker), step by step

Needed once. All steps are on your own machine; nothing is uploaded anywhere.

## 1. Install Docker Desktop (Windows 11)

1. Download Docker Desktop from the official site (docker.com/products/docker-desktop) and run the installer.
2. Keep "Use WSL 2 instead of Hyper-V" ticked. Reboot when asked.
3. Start Docker Desktop and wait until it says "Engine running".
4. Check in PowerShell:

```powershell
docker --version
docker run --rm hello-world
```

## 2. Start SonarQube (data is kept in Docker volumes)

```powershell
docker run -d --name sonarqube -p 9000:9000 `
  -v sonarqube_data:/opt/sonarqube/data -v sonarqube_extensions:/opt/sonarqube/extensions -v sonarqube_logs:/opt/sonarqube/logs `
  sonarqube:community
```

Wait about 2 minutes, then open http://localhost:9000 (first login `admin` / `admin`, you are forced to choose a new password;
keep it in your password manager, never in the repository).

If the container stops straight away on Windows/WSL2, run `wsl -d docker-desktop sysctl -w vm.max_map_count=262144` and start it again.

## 3. Create the project and a token

1. *Create project -> Manually*: project key `ApexPost`, display name `ApexPost`. Choose "Use the global setting" for new code (or "Previous version").
2. *Locally*, then *Generate a token* (name `local-scan`). Copy it once.
3. Put it in an environment variable for the current terminal only (never commit it):

```powershell
$env:SONAR_TOKEN = "<paste token here>"
```

## 4. Run the scan (baseline first, before any fix)

```powershell
./scripts/sonar-scan.ps1          # installs dotnet-sonarscanner (once), builds, runs tests with coverage, uploads
```

The script uses coverlet (OpenCover format) from the Week 5 test projects and excludes generated code (NSwag client, migrations).

## 5. Quality gate

*Quality Gates -> Create* `ApexPost Gate`, then add the conditions (see QUALITY-REPORT.md for the reasons):

| Metric (on New Code) | Operator | Value |
|----------------------|----------|-------|
| Coverage | is less than | 70 % |
| Security Hotspots Reviewed | is less than | 100 % |
| New Blocker issues | is greater than | 0 |
| New Critical issues | is greater than | 0 |
| Duplicated Lines | is greater than | 3 % |
| Maintainability / Reliability / Security rating | worse than | A |

Then *Project Settings -> Quality Gate* -> select `ApexPost Gate`. Re-run the scan.

## 6. Screenshots to take into docs/week6/

All in `docs/week6/sonar/`: `sonar-before-dashboard.png`, `sonar-before-overall-code.png`, `sonar-after-dashboard.png`, `sonar-after-overall-code.png`, `sonar-quality-gate-definition.png`.
Take the "before" screenshots **before** committing any fix on branch `week6/sonar-fixes`.

## Stop and start later

```powershell
docker stop sonarqube
docker start sonarqube
```
