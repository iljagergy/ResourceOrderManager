param(
    [ValidateSet('add','check','update','script','bundle')]
    [string]$Action = 'check',
    [string]$Name
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '..\src\ResourceOrderManager.Api'
$output = Join-Path $PSScriptRoot '..\deployment'

dotnet tool restore

switch ($Action) {
    'add' {
        if ([string]::IsNullOrWhiteSpace($Name)) {
            throw 'A migration name is required. Example: .\scripts\migrations.ps1 add AddFeatureName'
        }
        dotnet ef migrations add $Name --project $project
    }
    'check' {
        dotnet ef migrations has-pending-model-changes --project $project
    }
    'update' {
        dotnet ef database update --project $project
    }
    'script' {
        New-Item -ItemType Directory -Force -Path $output | Out-Null
        dotnet ef migrations script --idempotent --project $project --output (Join-Path $output 'migrations.sql')
    }
    'bundle' {
        New-Item -ItemType Directory -Force -Path $output | Out-Null
        dotnet ef migrations bundle --project $project --output (Join-Path $output 'efbundle') --force
    }
}

exit $LASTEXITCODE
