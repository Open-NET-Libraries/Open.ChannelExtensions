<#
Counts the lines of code in the two regions of the "Before and after" comparison and prints them.

One way of counting, for both: the lines of the region, without blank lines and without comment-only lines.
The README, the landing page, the "Before and after" article and the feature slideshow quote these numbers:
run this after changing either region, and update them together.
#>
param(
	[string]$Plain = (Join-Path $PSScriptRoot '..\samples\BeforeAfter.cs'),
	[string]$Extensions = (Join-Path $PSScriptRoot '..\samples\GettingStarted.cs')
)

$ErrorActionPreference = 'Stop'

function Get-RegionLineCount {
	param([string]$File, [string]$Name)
	$inside = $false
	$found = $false
	$count = 0
	foreach ($line in Get-Content -LiteralPath $File) {
		if ($line -match "^\s*#region\s+$([regex]::Escape($Name))\s*$") { $inside = $true; $found = $true; continue }
		if ($inside -and $line -match '^\s*#endregion') { return $count }
		if ($inside) {
			$text = $line.Trim()
			if ($text -ne '' -and -not $text.StartsWith('//')) { $count++ }
		}
	}
	if (-not $found) { throw "Region '$Name' not found in $File" }
	throw "Region '$Name' is not closed in $File"
}

"System.Threading.Channels alone: $(Get-RegionLineCount $Plain 'plain_pipeline') lines"
"With Open.ChannelExtensions:     $(Get-RegionLineCount $Extensions 'first_pipeline') lines"
