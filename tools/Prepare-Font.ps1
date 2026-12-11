param([string] $LocalFile)
$ErrorActionPreference = 'Stop'
$expected = '6bcb2a0703aa137e874fc2dffa85f6c21ba9a67fa329e81b8c801663af7e992a'
$url = 'https://raw.githubusercontent.com/notofonts/noto-cjk/main/Sans/OTF/Korean/NotoSansCJKkr-Regular.otf'
$target = Join-Path $PSScriptRoot '../Assets/PeerLab/Resources/PeerLab/NotoSansCJKkr-Regular.otf'
if ((Test-Path -LiteralPath $target) -and (Get-FileHash -LiteralPath $target).Hash -eq $expected) {
    Write-Output 'Korean font already verified.'
    return
}
$temporary = [IO.Path]::GetTempFileName()
try {
    if ($LocalFile) { Copy-Item -LiteralPath $LocalFile -Destination $temporary -Force }
    else { Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $temporary }
    if ((Get-FileHash -LiteralPath $temporary).Hash -ne $expected) {
        throw 'Font digest mismatch. Use the original Noto Sans CJK KR Regular file specified in README.'
    }
    Copy-Item -LiteralPath $temporary -Destination $target -Force
    Write-Output 'Verified and installed the Korean font.'
} finally {
    Remove-Item -LiteralPath $temporary -Force
}
