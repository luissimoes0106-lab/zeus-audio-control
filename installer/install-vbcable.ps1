# Baixa o VB-CABLE padrao OFICIAL da VB-Audio (pacote as-is, sem
# modificacao), confere o SHA-256 e abre o setup da propria VB-Audio
# elevado (um prompt de administrador). O ZEUS nao embute nem altera o
# driver: VB-CABLE e donationware da VB-Audio (www.vb-cable.com) e o
# readme do pacote nao permite integrar o pacote em outro instalador sem
# acordo do autor -- por isso o download e do site oficial e quem instala
# e o setup oficial, visivel para o usuario.
#
# Saida: 0 = setup oficial concluiu; 2 = hash nao confere (nada executado);
# 3 = download/extracao falhou; outro = codigo de saida do setup oficial.
param(
    [string]$Url = 'https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack46.zip',
    [string]$Sha256 = 'bc44e8974191a5a2427d6c979e2dab08dbb09925f3f435dfa2f0ba3e45b6eb90'
)
$ErrorActionPreference = 'Stop'
try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $work = Join-Path $env:TEMP 'ZEUS-VBCABLE'
    New-Item -ItemType Directory -Force $work | Out-Null
    $zip = Join-Path $work 'VBCABLE_Driver_Pack46.zip'
    Invoke-WebRequest -Uri $Url -OutFile $zip -UseBasicParsing
    $hash = (Get-FileHash -Algorithm SHA256 $zip).Hash.ToLowerInvariant()
    if ($hash -ne $Sha256.ToLowerInvariant()) {
        Write-Host "SHA-256 do VB-CABLE nao confere ($hash). Nada foi executado."
        exit 2
    }
    $extracted = Join-Path $work 'pack'
    if (Test-Path $extracted) { Remove-Item $extracted -Recurse -Force }
    Expand-Archive -Path $zip -DestinationPath $extracted -Force
    $setup = Join-Path $extracted 'VBCABLE_Setup_x64.exe'
    if (-not (Test-Path $setup)) { throw 'VBCABLE_Setup_x64.exe nao encontrado no pacote oficial.' }
    Write-Host 'Abrindo o setup oficial do VB-CABLE (VB-Audio). Clique em Install Driver.'
    $process = Start-Process -FilePath $setup -WorkingDirectory $extracted -Verb RunAs -Wait -PassThru
    exit $process.ExitCode
}
catch {
    Write-Host "VB-CABLE nao foi instalado: $($_.Exception.Message)"
    exit 3
}
