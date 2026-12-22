# Builds Aside.exe and runs the tests with the C# compiler that ships with Windows. No SDK needed.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$references = 'UIAutomationClient', 'UIAutomationTypes', 'WindowsBase' | ForEach-Object { "/r:$framework\WPF\$_.dll" }
$sources = Get-ChildItem src\*.cs | ForEach-Object FullName
New-Item -ItemType Directory -Force dist | Out-Null

function Compile {
    & "$framework\csc.exe" /nologo /optimize /warnaserror $references @args
    if ($LASTEXITCODE) { throw 'Build failed.' }
}

Compile /target:exe /main:Aside.Tests.Tests /out:dist\Tests.exe $sources tests\Tests.cs
& .\dist\Tests.exe
if ($LASTEXITCODE) { throw 'Tests failed.' }

Compile /target:winexe /win32icon:assets\aside.ico /out:dist\Aside.exe $sources
Write-Host "Built $PSScriptRoot\dist\Aside.exe"
