# Billex Local Print Service – Install / Uninstall
# Run PowerShell as Administrator

param(
    [Parameter(Position=0)]
    [ValidateSet("install","uninstall","start","stop","status")]
    [string]$Action = "install"
)

$ServiceName  = "BillexLocalPrintService"
$DisplayName  = "Billex Local Print Service"
$Description  = "Local thermal/receipt printer service for Billex billing system"

# Build self-contained exe relative to this script
$ProjectDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$PublishDir = Join-Path $ProjectDir "publish"
$ExePath    = Join-Path $PublishDir "LocalPrintService.exe"

switch ($Action) {
    "install" {
        Write-Host "Building Local Print Service..." -ForegroundColor Cyan
        dotnet publish "$ProjectDir\LocalPrintService.csproj" -c Release -o $PublishDir --self-contained false
        if ($LASTEXITCODE -ne 0) { Write-Error "Build failed"; exit 1 }

        Write-Host "Installing Windows Service: $ServiceName" -ForegroundColor Cyan
        sc.exe create $ServiceName binPath= "`"$ExePath`"" start= auto DisplayName= "`"$DisplayName`""
        sc.exe description $ServiceName "`"$Description`""
        sc.exe start $ServiceName
        Write-Host "Service installed and started!" -ForegroundColor Green
    }
    "uninstall" {
        Write-Host "Stopping and removing service: $ServiceName" -ForegroundColor Yellow
        sc.exe stop $ServiceName 2>$null
        Start-Sleep -Seconds 2
        sc.exe delete $ServiceName
        Write-Host "Service removed." -ForegroundColor Green
    }
    "start" {
        sc.exe start $ServiceName
    }
    "stop" {
        sc.exe stop $ServiceName
    }
    "status" {
        sc.exe query $ServiceName
    }
}
