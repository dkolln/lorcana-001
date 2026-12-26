# Makes dist\lorcana-offline.zip: the project plus the downloaded card library,
# so whoever installs it never has to fetch a card.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

if (-not (Test-Path "$root\snapshot\complete.txt")) {
    throw "There is no complete card library in snapshot\. Run 'docker compose run --rm snapshot' first."
}

# Only files git knows about, so accounts and inventories are never packed
$source = git -C $root ls-files
if (-not $source) { throw 'git did not list any project files.' }
$library = Get-ChildItem "$root\snapshot" -Recurse -File |
    Where-Object { $_.Extension -ne '.tmp' } |
    ForEach-Object { $_.FullName.Substring($root.Length + 1) }

New-Item -ItemType Directory -Force "$root\dist" | Out-Null
$zipPath = "$root\dist\lorcana-offline.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath }

$zip = [System.IO.Compression.ZipFile]::Open($zipPath, 'Create')
try {
    foreach ($file in @($source) + @($library)) {
        $name = 'lorcana/' + $file.Replace('\', '/')
        # The card images are already compressed
        $level = if ($file -like '*.avif') { 'NoCompression' } else { 'Optimal' }
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $root $file), $name, $level) | Out-Null
    }
}
finally {
    $zip.Dispose()
}

'{0}: {1} files, {2:N0} MB' -f $zipPath, (@($source).Count + @($library).Count), ((Get-Item $zipPath).Length / 1MB)
