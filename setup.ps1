$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $version = (Get-Content global.json -Raw | ConvertFrom-Json).sdk.version
    if (!(Test-Path .dotnet/dotnet.exe) -or !(Test-Path ".dotnet/sdk/$version/dotnet.dll")) {
        New-Item -ItemType Directory -Force .dotnet | Out-Null
        $url = 'https://raw.githubusercontent.com/dotnet/install-scripts/ee83f9c42135205be4e0503bd472b6f99c9b7d51/src/dotnet-install.ps1'
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile .dotnet/dotnet-install.ps1
        & ./.dotnet/dotnet-install.ps1 -JsonFile global.json -InstallDir "$PSScriptRoot/.dotnet" -NoPath
    }

    & ./.dotnet/dotnet.exe restore --locked-mode
    exit $LASTEXITCODE
} finally {
    Pop-Location
}
