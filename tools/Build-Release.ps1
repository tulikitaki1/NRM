param(
    [string]$Configuration = "Release",
    [string]$OutputDir = ""
)

$ErrorActionPreference = "Stop"

$ModRoot = Split-Path -Parent $PSScriptRoot
$SrcProj = Join-Path $ModRoot "src\NRM.csproj"
$EverestYaml = Join-Path $ModRoot "everest.yaml"
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $CelesteRoot = Split-Path -Parent (Split-Path -Parent $ModRoot)
    $OutputDir = Join-Path $CelesteRoot "NRM_GitHub_Release"
}
$StageDir = Join-Path $ModRoot "src\obj\release_stage"

if (-not (Test-Path $EverestYaml)) {
    throw "No se encontró everest.yaml en $EverestYaml"
}

$yamlText = Get-Content -Path $EverestYaml -Raw -Encoding UTF8
$modName = if ($yamlText -match "(?m)^\s*-\s*Name:\s*(\S+)") { $Matches[1].Trim() } else { "NRM" }
$version = if ($yamlText -match "(?m)^\s*Version:\s*(\S+)") { $Matches[1].Trim() } else { throw "No se pudo leer Version desde everest.yaml" }

$scratch = "C:\Users\darli\.gemini\antigravity\brain\bd27cdc2-ed9d-4a80-a278-dfcbc8aa05b3\scratch"
if (Test-Path $scratch) {
    $env:DOTNET_CLI_HOME = Join-Path $scratch "dotnet_home"
    $env:NUGET_PACKAGES = Join-Path $scratch "nuget_pkgs"
    $env:TEMP = Join-Path $scratch "temp"
    $env:TMP = Join-Path $scratch "temp"
    $env:APPDATA = Join-Path $scratch "appdata"
    $env:LOCALAPPDATA = Join-Path $scratch "localappdata"
}
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$buildArgs = @("build", $SrcProj, "-c", $Configuration, "-m:1", "/p:UseSharedCompilation=false", "--nologo")
$nugetConfig = if ($env:APPDATA) { Join-Path $env:APPDATA "NuGet\NuGet.Config" } else { "" }
if (-not [string]::IsNullOrEmpty($nugetConfig) -and (Test-Path $nugetConfig)) {
    $buildArgs += "/p:RestoreConfigFile=$nugetConfig"
}

Write-Host "Compilando $modName v$version ($Configuration)..."
& dotnet @buildArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build falló con código de salida $LASTEXITCODE"
}

$dllPath = Join-Path $ModRoot "src\bin\$Configuration\net8.0\$modName.dll"
if (-not (Test-Path $dllPath)) {
    throw "No se encontró el ensamblado compilado en $dllPath"
}

if (Test-Path $StageDir) {
    Remove-Item -Path $StageDir -Recurse -Force
}
New-Item -ItemType Directory -Path $StageDir -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $StageDir "Dialog") -Force | Out-Null
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

Copy-Item -Path $dllPath -Destination (Join-Path $StageDir "$modName.dll") -Force
Copy-Item -Path $EverestYaml -Destination (Join-Path $StageDir "everest.yaml") -Force
Copy-Item -Path (Join-Path $ModRoot "emotes.txt") -Destination (Join-Path $StageDir "emotes.txt") -Force
Copy-Item -Path (Join-Path $ModRoot "README.txt") -Destination (Join-Path $StageDir "README.txt") -Force
Copy-Item -Path (Join-Path $ModRoot "Dialog\English.txt") -Destination (Join-Path $StageDir "Dialog\English.txt") -Force
Copy-Item -Path (Join-Path $ModRoot "Dialog\Spanish.txt") -Destination (Join-Path $StageDir "Dialog\Spanish.txt") -Force

$zipPath = Join-Path $OutputDir "$modName.zip"
if (Test-Path $zipPath) {
    Remove-Item -Path $zipPath -Force
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $stageUri = (Resolve-Path $StageDir).Path.TrimEnd('\', '/') + '\'
    $files = Get-ChildItem -Path $StageDir -File -Recurse | Sort-Object FullName
    foreach ($file in $files) {
        $relPath = $file.FullName.Substring($stageUri.Length).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $relPath, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $zip.Dispose()
    Remove-Item -Path $StageDir -Recurse -Force -ErrorAction SilentlyContinue
}

if (-not ("NrmReleaseHasher" -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.IO;

public static class NrmReleaseHasher
{
    private const ulong Prime1 = 11400714785074694791UL;
    private const ulong Prime2 = 14029467366897019727UL;
    private const ulong Prime3 = 1609587929392839161UL;
    private const ulong Prime4 = 9650029242287828579UL;
    private const ulong Prime5 = 2870177450012600261UL;

    private static ulong RotL(ulong val, int bits)
    {
        return (val << bits) | (val >> (64 - bits));
    }

    private static ulong Round(ulong acc, ulong input)
    {
        acc += input * Prime2;
        acc = RotL(acc, 31);
        acc *= Prime1;
        return acc;
    }

    private static ulong MergeRound(ulong acc, ulong val)
    {
        val = Round(0, val);
        acc ^= val;
        acc = acc * Prime1 + Prime4;
        return acc;
    }

    public static string ComputeXXHash64Hex(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        int len = data.Length;
        int idx = 0;
        ulong h64;

        if (len >= 32)
        {
            ulong v1 = unchecked(Prime1 + Prime2);
            ulong v2 = Prime2;
            ulong v3 = 0UL;
            ulong v4 = unchecked(0UL - Prime1);

            while (idx <= len - 32)
            {
                v1 = Round(v1, BitConverter.ToUInt64(data, idx)); idx += 8;
                v2 = Round(v2, BitConverter.ToUInt64(data, idx)); idx += 8;
                v3 = Round(v3, BitConverter.ToUInt64(data, idx)); idx += 8;
                v4 = Round(v4, BitConverter.ToUInt64(data, idx)); idx += 8;
            }

            h64 = RotL(v1, 1) + RotL(v2, 7) + RotL(v3, 12) + RotL(v4, 18);
            h64 = MergeRound(h64, v1);
            h64 = MergeRound(h64, v2);
            h64 = MergeRound(h64, v3);
            h64 = MergeRound(h64, v4);
        }
        else
        {
            h64 = Prime5;
        }

        h64 += (ulong)len;

        while (idx <= len - 8)
        {
            ulong k1 = Round(0, BitConverter.ToUInt64(data, idx));
            h64 ^= k1;
            h64 = RotL(h64, 27) * Prime1 + Prime4;
            idx += 8;
        }

        if (idx <= len - 4)
        {
            h64 ^= (ulong)BitConverter.ToUInt32(data, idx) * Prime1;
            h64 = RotL(h64, 23) * Prime2 + Prime3;
            idx += 4;
        }

        while (idx < len)
        {
            h64 ^= data[idx] * Prime5;
            h64 = RotL(h64, 11) * Prime1;
            idx++;
        }

        h64 ^= h64 >> 33;
        h64 *= Prime2;
        h64 ^= h64 >> 29;
        h64 *= Prime3;
        h64 ^= h64 >> 32;

        return h64.ToString("x16");
    }
}
"@
}

$xxHash = [NrmReleaseHasher]::ComputeXXHash64Hex($zipPath)
$unixTime = [int][DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$downloadUrl = "https://github.com/tulikitaki1/NRM/releases/download/v$version/$modName.zip"

$updateYamlPath = Join-Path $OutputDir "update.yaml"
$updateYamlContent = @"
$modName`:
  Name: $modName
  Version: $version
  LastUpdate: $unixTime
  URL: $downloadUrl
  xxHash:
    - $xxHash
  MirrorName: GitHub (tulikitaki1)
"@

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($updateYamlPath, $updateYamlContent, $utf8NoBom)

$zipSize = (Get-Item $zipPath).Length
Write-Host "Release generado correctamente:"
Write-Host "  ZIP:         $zipPath ($zipSize bytes)"
Write-Host "  update.yaml: $updateYamlPath"
Write-Host "  xxHash64:    $xxHash"
Write-Host "  URL:         $downloadUrl"
