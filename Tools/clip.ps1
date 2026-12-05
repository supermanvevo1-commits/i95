# Makes a phone-sized copy of a recorded clip: 720p, H.264, small enough to send quickly (a 20 s clip comes to a few MB).
# Usage: Tools\clip.ps1 <name>   (reads .livebridge/clips/<name>.mp4, writes .livebridge/clips/<name>_phone.mp4)
param([Parameter(Mandatory = $true)][string]$Name)
$dir = Join-Path $PSScriptRoot "..\.livebridge\clips"
$src = Join-Path $dir "$Name.mp4"; $dst = Join-Path $dir "${Name}_phone.mp4"
if (-not (Test-Path $src)) { "no clip $src"; exit 1 }
& ffmpeg -y -loglevel error -i $src -vf "scale=1280:-2" -c:v libx264 -preset veryfast -crf 28 -c:a aac -b:a 96k -movflags +faststart $dst
$mb = (Get-Item $dst).Length / 1MB
"{0} ({1:F1} MB)" -f (Resolve-Path $dst), $mb
