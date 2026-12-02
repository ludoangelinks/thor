# Génère une fois les assemblies d'interop RDP (équivalent tlbimp + aximp) dans /lib.
# À exécuter avec Windows PowerShell 5.1 (powershell.exe), qui tourne sur .NET Framework
# et expose donc System.Windows.Forms.Design.AxImporter (le moteur utilisé par aximp.exe).
#   powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\gen-rdp-interop.ps1
param(
    [string]$Ocx = "$env:WINDIR\System32\mstscax.dll",
    [string]$OutDir = (Join-Path $PSScriptRoot '..\lib')
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core') { throw 'Lancer avec powershell.exe (Windows PowerShell 5.1), pas pwsh.' }
New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir = (Resolve-Path $OutDir).Path

Add-Type -ReferencedAssemblies System.Design, System.Windows.Forms -TypeDefinition @'
using System;
using System.IO;
using System.Windows.Forms.Design;
public static class RdpInteropGenerator
{
    public static string Run(string ocx, string outDir)
    {
        var options = new AxImporter.Options();
        options.outputDirectory = outDir;
        options.overwriteRCW = true;
        options.genSources = true;
        options.silentMode = true;
        options.noLogo = true;
        var importer = new AxImporter(options);
        string ax = importer.GenerateFromFile(new FileInfo(ocx));
        return ax + " | " + string.Join(", ", importer.GeneratedAssemblies);
    }
}
'@
[RdpInteropGenerator]::Run($Ocx, $OutDir)
Get-ChildItem $OutDir | Select-Object Name, Length
