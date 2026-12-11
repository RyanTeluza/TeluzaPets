param([string]$Project)
# Prints the <Version> of a .NET project file (read as XML so nothing else on the line interferes).
[xml]$doc = Get-Content -LiteralPath $Project
$version = $doc.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { $version = '1.0.0' }
Write-Output $version
