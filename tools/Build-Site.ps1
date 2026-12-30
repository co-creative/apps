# Builds the complete site in _site: the landing page at /, and every app of apps/*/app.json that has a project at /<folder>/.
# Needs PowerShell 7, the .NET SDK with the wasm-tools workload, and the files of tools/Restore-Ocr.ps1.
param([string] $Output = "$PSScriptRoot/../_site")
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$root = Resolve-Path "$PSScriptRoot/.."
$apps = foreach ($file in Get-ChildItem "$root/apps/*/app.json") {
    $app = Get-Content $file -Raw | ConvertFrom-Json -AsHashtable
    $app.folder = $file.Directory.Name
    $app.icon = Get-Content "$($file.Directory)/icon.svg" -Raw
    $app
}

# Only ever clears a folder this script made.
if (Test-Path $Output) {
    if (-not (Test-Path "$Output/.nojekyll")) { throw "$Output exists and isn't a site made by this script." }
    Remove-Item $Output -Recurse -Force
}
New-Item -ItemType Directory $Output | Out-Null
New-Item "$Output/.nojekyll" | Out-Null

foreach ($app in $apps | Where-Object { $_.project }) {
    $published = "$root/artifacts/publish/$($app.folder)"
    if (Test-Path $published) { Remove-Item $published -Recurse -Force }
    dotnet publish "$root/apps/$($app.folder)/$($app.project)" -c Release -o $published -v quiet --nologo
    Copy-Item "$published/wwwroot" "$Output/$($app.folder)" -Recurse
    # The landing page uses the design system from the same package as the apps.
    New-Item -ItemType Directory -Force "$Output/assets" | Out-Null
    Copy-Item "$published/wwwroot/_content/CoCreative.Tokens", "$published/wwwroot/_content/CoCreative.UI" "$Output/assets" -Recurse -Force
}

$encode = { param($text) [System.Net.WebUtility]::HtmlEncode($text) }
$tiles = foreach ($app in $apps | Sort-Object { -not $_.project }, { $_.title }) {
    $title = & $encode $app.title
    $heading = $app.project ? "<a href=`"$($app.folder)/`">$title</a>" : $title
    $meta = & $encode "$($app.status) · $($app.libraries -join ', ')"
    $svg = $app.icon.Trim().Replace('<svg ', '<svg aria-hidden="true" ')
    @"
      <li class="tile$($app.project ? '' : ' planned')">
        $svg
        <h2>$heading</h2>
        <p>$(& $encode $app.description)</p>
        <p class="meta">$meta</p>
      </li>
"@
}
$list = "<ul class=`"tiles`">`n$($tiles -join "`n")`n    </ul>"
$page = (Get-Content "$root/landing/index.html" -Raw) -replace '(?s)<!-- tools/Build-Site.*?<!-- tiles -->', $list.Replace('$', '$$')
Set-Content "$Output/index.html" $page -NoNewline
Copy-Item "$root/landing/landing.css" $Output
# A temporary test, not linked from anywhere.
Copy-Item "$root/connection-test" $Output -Recurse
Write-Host "Built $Output"
