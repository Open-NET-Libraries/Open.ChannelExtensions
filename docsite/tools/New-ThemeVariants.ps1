<#
.SYNOPSIS
  Writes a light and a dark copy of every theme-aware SVG in docsite/images, for the site's theme switch.

.DESCRIPTION
  Each banner and diagram is one SVG with a light palette in :root and a dark palette in
  @media (prefers-color-scheme: dark). That media query follows the operating system, which is right for
  the README on GitHub and nuget.org, but the docs site has its own light/dark switch. So the site shows two
  copies of each image and CSS hides the one that does not match the site's theme
  (templates/custom/public/main.css, classes themed-light and themed-dark).

  For every docsite/images/*.svg that has a prefers-color-scheme block, this writes
  docsite/images/themed/<name>-light.svg (the block removed) and <name>-dark.svg (the block's rules applied
  unconditionally). The output is generated, never committed: the docs workflow runs this before DocFX.

.EXAMPLE
  pwsh docsite/tools/New-ThemeVariants.ps1
#>
#Requires -Version 7.0
[CmdletBinding()]
param(
  [string]$Images = (Join-Path $PSScriptRoot '..\images')
)

$ErrorActionPreference = 'Stop'
$out = Join-Path $Images 'themed'
New-Item -ItemType Directory -Force -Path $out | Out-Null

# Finds "@media (prefers-color-scheme: dark) {" and the index of its matching closing brace.
function Find-DarkBlock([string]$text) {
  $m = [regex]::Match($text, '@media\s*\(\s*prefers-color-scheme\s*:\s*dark\s*\)\s*\{')
  if (-not $m.Success) { return $null }
  $depth = 1
  for ($i = $m.Index + $m.Length; $i -lt $text.Length; $i++) {
    if ($text[$i] -eq '{') { $depth++ }
    elseif ($text[$i] -eq '}') { $depth--; if ($depth -eq 0) { return @{ Start = $m.Index; BodyStart = $m.Index + $m.Length; End = $i } } }
  }
  throw 'Unbalanced braces after @media (prefers-color-scheme: dark).'
}

$written = 0
foreach ($file in Get-ChildItem -LiteralPath $Images -Filter *.svg -File) {
  $text = [System.IO.File]::ReadAllText($file.FullName)
  $block = Find-DarkBlock $text
  if (-not $block) { continue }
  if (Find-DarkBlock $text.Substring($block.End + 1)) { throw "$($file.Name) has more than one prefers-color-scheme: dark block." }

  $light = $text.Remove($block.Start, $block.End - $block.Start + 1)
  # The dark rules come after the light ones in the stylesheet, so applying them unconditionally overrides them.
  $dark = $text.Remove($block.End, 1).Remove($block.Start, $block.BodyStart - $block.Start)

  $base = [System.IO.Path]::GetFileNameWithoutExtension($file.Name)
  [System.IO.File]::WriteAllText((Join-Path $out "$base-light.svg"), $light)
  [System.IO.File]::WriteAllText((Join-Path $out "$base-dark.svg"), $dark)
  $written++
}

if ($written -eq 0) { throw "No theme-aware SVG found in $Images." }
"Wrote light and dark copies of $written image(s) to $out."
