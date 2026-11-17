param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = "Stop"

Push-Location $ProjectRoot
try {
    dotnet csharpier check Assets/Railway
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    dotnet run --project tools/SourceLint/SourceLint.csproj -- $ProjectRoot
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
