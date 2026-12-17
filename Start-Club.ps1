param([string]$Instance)
$ErrorActionPreference = 'Stop'
$previous = $env:ConnectionStrings__Club
try {
    if ($Instance) {
        $builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
        $builder['Data Source'] = $Instance
        $builder['Initial Catalog'] = 'TeloMechty'
        $builder['Integrated Security'] = $true
        $builder['Encrypt'] = $true
        $builder['TrustServerCertificate'] = $Instance -match '^(\.|localhost|\(local\))(\\|$)'
        $env:ConnectionStrings__Club = $builder.ConnectionString
    }
    $project = Join-Path $PSScriptRoot 'src/FitnessClub.Client'
    dotnet run --project $project -- --setup
    if ($LASTEXITCODE) { throw "Application failed ($LASTEXITCODE)" }
} finally {
    $env:ConnectionStrings__Club = $previous
}
