$p = "C:\Users\Admin\photos_deepseek\repoz\src\LzsCover.App\Controls\MatrixGrid.cs"
$c = Get-Content -Raw -Encoding UTF8 $p
$map = [ordered]@{
    'PanelBrush'         = '#0F1B30'
    'GridBrush'          = '#26344C'
    'HeaderBrush'        = '#93A7C0'
    'BitOnBrush'         = '#F4F8FF'
    'BitOffBrush'        = '#3E5270'
    'CoveredBrush'       = '#93A7C0'
    'CoveredWashBrush'   = '#16233A'
    'SelectedWashBrush'  = '#1D2C45'
    'SelectedBarBrush'   = '#4C86E0'
    'DangerBrush'        = '#D9534F'
    'DangerWashBrush'    = '#2A1A18'
    'HoverBrush'         = '#4C86E0'
    'FlashWashBrush'     = '#1B2C48'
    'ActiveWashBrush'    = '#1A2B47'
    'MaskStripBrush'     = '#0B1526'
    'MaskLabelBrush'     = '#7E93AF'
    'MaskOnBrush'        = '#D3DEEC'
    'MaskOffBrush'       = '#3E5270'
    'ElementFillBrush'   = '#17263E'
    'ElementMaskedBrush' = '#0E1A2C'
    'ElementBorderBrush' = '#2A3A55'
    'ElementDimText'     = '#3E5270'
    'StateBrush'         = '#7E93AF'
    'BitOffText'         = '#5A7090'
}
foreach ($k in $map.Keys) {
    $pattern = '(' + $k + ' = Frozen\(")#[0-9A-Fa-f]{6}("\))'
    $replacement = '${1}' + $map[$k] + '${2}'
    $c = [regex]::Replace($c, $pattern, $replacement)
}
[System.IO.File]::WriteAllText($p, $c, (New-Object System.Text.UTF8Encoding($false)))
Select-String -Path $p -Pattern 'Frozen\("' | Select-Object -First 8 | ForEach-Object { $_.Line.Trim() }
