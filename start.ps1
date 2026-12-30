<#
.SYNOPSIS
Starts SQL Server and the emulators in Docker, and waits until they are ready.

.DESCRIPTION
On the first run it also creates three git-ignored files with a random database password: deploy/.env,
src/DispatchService/Dispatch.Functions/local.settings.json and src/DispatchService/Dispatch.Api/appsettings.Development.json.
It is safe to run again.
#>
$ErrorActionPreference = 'Stop'

$composeFile = Join-Path $PSScriptRoot 'deploy/docker-compose.yml'
$passwordFile = Join-Path $PSScriptRoot 'deploy/.env'
$settingsFile = Join-Path $PSScriptRoot 'src/DispatchService/Dispatch.Functions/local.settings.json'
$settingsExample = Join-Path $PSScriptRoot 'src/DispatchService/Dispatch.Functions/local.settings.example.json'
$apiSettingsFile = Join-Path $PSScriptRoot 'src/DispatchService/Dispatch.Api/appsettings.Development.json'

function New-Password {
    $bytes = New-Object byte[] 24
    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    $random.GetBytes($bytes)
    $random.Dispose()

    # Hex digits need no escaping in the files; the ending satisfies SQL Server's password rules.
    return [BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant() + 'Aa1'
}

# Settings that were added to the example after local.settings.json was created. Existing values stay as they are.
function Add-NewSettings {
    $settings = Get-Content $settingsFile -Raw | ConvertFrom-Json
    $example = Get-Content $settingsExample -Raw | ConvertFrom-Json
    $newSettings = @($example.Values.PSObject.Properties | Where-Object { -not $settings.Values.PSObject.Properties[$_.Name] })

    if ($newSettings.Count -eq 0) {
        return
    }

    foreach ($setting in $newSettings) {
        $settings.Values | Add-Member -NotePropertyName $setting.Name -NotePropertyValue $setting.Value
        Write-Host "Added $($setting.Name) to local.settings.json."
    }

    [IO.File]::WriteAllText($settingsFile, ($settings | ConvertTo-Json -Depth 10))
}

function Initialize-Settings {
    $hasPassword = Test-Path $passwordFile
    $hasSettings = Test-Path $settingsFile

    if ($hasPassword -and $hasSettings) {
        Add-NewSettings
        return
    }

    if ($hasPassword -or $hasSettings) {
        throw "Only one of $passwordFile and $settingsFile exists, and they must hold the same password. " +
            'Remove it to get two new files, or create the other one from its example.'
    }

    $password = New-Password
    $settings = [IO.File]::ReadAllText($settingsExample).Replace('<same as in deploy/.env>', $password)
    [IO.File]::WriteAllText($passwordFile, "SQL_PASSWORD=$password`n")
    [IO.File]::WriteAllText($settingsFile, $settings)
    Write-Host 'Created deploy/.env and local.settings.json with a random password.'
}

# The API needs three of the same settings. It gets a copy, so that both apps use the same database and workflow engine.
function Initialize-ApiSettings {
    if (Test-Path $apiSettingsFile) {
        return
    }

    $values = (Get-Content $settingsFile -Raw | ConvertFrom-Json).Values
    $apiSettings = $values | Select-Object DURABLE_TASK_SCHEDULER_CONNECTION_STRING, TASKHUB_NAME, SqlConnectionString
    [IO.File]::WriteAllText($apiSettingsFile, ($apiSettings | ConvertTo-Json))
    Write-Host 'Created appsettings.Development.json for the API.'
}

# The port of this emulator answers before the queues exist, so ask the emulator itself.
function Wait-ServiceBus {
    $deadline = (Get-Date).AddSeconds(60)

    while ((Get-Date) -lt $deadline) {
        try {
            Invoke-RestMethod http://127.0.0.1:5300/health -TimeoutSec 3 | Out-Null
            return
        }
        catch { # Windows PowerShell and PowerShell 7 each have their own exception for "no answer yet".
            Start-Sleep -Milliseconds 500
        }
    }

    throw "The Service Bus emulator isn't ready. See: docker compose -f deploy/docker-compose.yml logs servicebus"
}

function Wait-Port([string] $name, [int] $port) {
    $deadline = (Get-Date).AddSeconds(60)

    while ((Get-Date) -lt $deadline) {
        $client = New-Object Net.Sockets.TcpClient
        try {
            $client.Connect('127.0.0.1', $port)
            return
        }
        catch [Net.Sockets.SocketException] {
            Start-Sleep -Milliseconds 500
        }
        finally {
            $client.Dispose()
        }
    }

    throw "$name doesn't answer on port $port. See: docker compose -f deploy/docker-compose.yml logs"
}

docker info --format '{{.ServerVersion}}' | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Docker isn't running. Start Docker Desktop and try again."
}

Initialize-Settings
Initialize-ApiSettings

docker compose -f $composeFile up --detach --wait --wait-timeout 180
if ($LASTEXITCODE -ne 0) {
    throw 'Not all containers started. See: docker compose -f deploy/docker-compose.yml logs'
}

Wait-Port 'Durable Task Scheduler emulator' 8080
Wait-Port 'Azurite' 10000
Wait-ServiceBus

# Creates the database if needed, and the tables that are missing. The tool reads the connection string from the environment.
$env:SqlConnectionString = (Get-Content $settingsFile -Raw | ConvertFrom-Json).Values.SqlConnectionString
Push-Location $PSScriptRoot
try {
    dotnet tool restore
    if ($LASTEXITCODE -eq 0) {
        dotnet ef database update --project src/DispatchService/Dispatch.Infrastructure
    }
    if ($LASTEXITCODE -ne 0) {
        throw 'SQL Server runs, but the database could not be updated. If the app is running, stop it and try again.'
    }
}
finally {
    Pop-Location
    Remove-Item Env:SqlConnectionString
}

Write-Host 'Ready: SQL Server, Azurite, and the emulators of Service Bus and Durable Task Scheduler (dashboard on http://localhost:8082).'
