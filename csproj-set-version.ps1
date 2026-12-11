param([string]$Project, [string]$Version)
# Stamps a new <Version> into a .NET project file.
$text = [IO.File]::ReadAllText($Project)
$text = [regex]::Replace($text, '<Version>[^<]*</Version>', '<Version>' + $Version + '</Version>')
[IO.File]::WriteAllText($Project, $text)
