# Rendert jede PDF-Seite als PNG (Windows.Data.Pdf). Ohne Umlaute: Windows PowerShell 5.1 liest die Datei als ANSI.
param([Parameter(Mandatory)][string]$Pdf, [Parameter(Mandatory)][string]$Ziel, [int]$Breite = 1240)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime]
$null = [Windows.Data.Pdf.PdfDocument, Windows.Data.Pdf, ContentType = WindowsRuntime]
$null = [Windows.Storage.Streams.InMemoryRandomAccessStream, Windows.Storage.Streams, ContentType = WindowsRuntime]

$methoden = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 }
$mitErgebnis = $methoden | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
$ohneErgebnis = $methoden | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' } | Select-Object -First 1
function Warten($vorgang, [type]$typ) { $task = $mitErgebnis.MakeGenericMethod($typ).Invoke($null, @($vorgang)); $task.Wait(); $task.Result }

$datei = Warten ([Windows.Storage.StorageFile]::GetFileFromPathAsync((Resolve-Path $Pdf).Path)) ([Windows.Storage.StorageFile])
$dokument = Warten ([Windows.Data.Pdf.PdfDocument]::LoadFromFileAsync($datei)) ([Windows.Data.Pdf.PdfDocument])
for ($i = 0; $i -lt $dokument.PageCount; $i++) {
    $strom = New-Object Windows.Storage.Streams.InMemoryRandomAccessStream
    $optionen = New-Object Windows.Data.Pdf.PdfPageRenderOptions
    $optionen.DestinationWidth = $Breite
    $ohneErgebnis.Invoke($null, @($dokument.GetPage($i).RenderToStreamAsync($strom, $optionen))).Wait()
    $ausgabe = [IO.File]::Create((Join-Path (Resolve-Path $Ziel).Path ("seite-{0:d2}.png" -f ($i + 1))))
    [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($strom.GetInputStreamAt(0)).CopyTo($ausgabe)
    $ausgabe.Close()
}
"Seiten: $($dokument.PageCount)"
