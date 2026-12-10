$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot

function Require([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

function Read-ProjectFile([string]$RelativePath) {
    return Get-Content -Raw -LiteralPath (Join-Path $projectRoot $RelativePath)
}

function Get-PngDimensions([string]$RelativePath) {
    $path = Join-Path $projectRoot $RelativePath
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $signature = [byte[]](137, 80, 78, 71, 13, 10, 26, 10)
    Require ($bytes.Length -ge 26) "$RelativePath is too short to be a PNG."
    for ($i = 0; $i -lt $signature.Length; $i++) {
        Require ($bytes[$i] -eq $signature[$i]) "$RelativePath is not a PNG."
    }
    $width = [uint32]$bytes[16] * 16777216 + [uint32]$bytes[17] * 65536 + [uint32]$bytes[18] * 256 + $bytes[19]
    $height = [uint32]$bytes[20] * 16777216 + [uint32]$bytes[21] * 65536 + [uint32]$bytes[22] * 256 + $bytes[23]
    return [PSCustomObject]@{ Width = $width; Height = $height; ColorType = $bytes[25] }
}

$scene = Read-ProjectFile 'Assets/Scenes/SampleScene.unity'
$localText = Read-ProjectFile 'Assets/Scripts/LocalText.cs'
$gameCore = Read-ProjectFile 'Assets/Scripts/GameCore.cs'
$adsService = Read-ProjectFile 'Assets/Scripts/AdsService.cs'
$platformUi = Read-ProjectFile 'Assets/Scripts/BunkerPlatformUI.cs'
$platformBridge = Read-ProjectFile 'Assets/Scripts/PlatformBridge.cs'
$buildScript = Read-ProjectFile 'Assets/Editor/BunkerBuild.cs'
$workflow = Read-ProjectFile '.github/workflows/ios-ipa.yml'
$manifest = Read-ProjectFile 'Packages/manifest.json'

Require ($scene -match '(?s)m_Name: Language.{0,400}m_IsActive: 1') 'The Language button is not active in SampleScene.'
Require ($scene -match 'm_Text: "\\u0420\\u0443\\u0441\\u0441\\u043A\\u0438\\u0439 / English"') 'The language button does not say Русский / English.'
Require ($scene -match 'm_MethodName: ToggleLanguage') 'The language button is not wired to ToggleLanguage.'
Require ($localText -match 'Pick\(ru, en\)') 'LocalText no longer selects between Russian and English.'
Require ($gameCore -match 'PlayerPrefs\.SetString\("BunkerLanguage"') 'Language selection is not persisted independently in PlayerPrefs.'
Require ($gameCore -match 'GetComponentsInChildren<LocalText>\(true\)') 'Visible LocalText components are not refreshed after switching language.'
Require ($gameCore -match 'platform\.RefreshLanguage\(\)') 'Platform-owned windows are not refreshed after switching language.'
Require ($platformBridge -match 'LocalText\.Pick\("Локальный рекорд: ", "Local best: "\)') 'The leaderboard text is not localized.'
Require ($buildScript -match 'runtimeControls = \{ "Food" \}') 'The runtime-updated food upgrade label is missing from the localization audit.'

$englishSceneEntries = [regex]::Matches($scene, '(?m)^  en: (.*)$')
Require ($englishSceneEntries.Count -ge 17) "Expected at least 17 localized scene strings; found $($englishSceneEntries.Count)."
foreach ($entry in $englishSceneEntries) {
    Require (-not [string]::IsNullOrWhiteSpace($entry.Groups[1].Value)) 'A scene English translation is empty.'
    Require ($entry.Groups[1].Value -notmatch '\\u04[0-9A-Fa-f]{2}') 'A scene English translation contains Cyrillic.'
}

$englishWeaponEntries = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Assets/GameData/Weapons') -Recurse -Filter '*.asset' |
    Select-String -Pattern '^  titleEn: (.+)$'
Require ($englishWeaponEntries.Count -ge 20) "Expected at least 20 English weapon names; found $($englishWeaponEntries.Count)."

Require ($adsService -match '#if BUNKER_ADS_SDK && \(UNITY_IOS \|\| UNITY_EDITOR\)') 'AdsService is not compile-guarded for the ads build.'
Require ($platformUi -match 'BunkerVariant\.WithAds') 'Ad UI is not gated by the build variant.'
Require ($buildScript -match 'HasExtraScriptingDefine\("BUNKER_ADS_SDK"\)') 'The ads build does not verify its command-line scripting define.'
Require ($buildScript -match '"AlliedUnitLimitNotice"') 'The runtime-updated allied limit notice is missing from the localization audit.'
Require ($buildScript -match 'SetIOSPlatformIcons\(icon\)') 'The iOS build does not populate Unity platform App Icon slots.'
Require ($buildScript -match 'PlayerSettings\.SetPlatformIcons') 'The iOS build still relies only on the legacy icon API.'
Require ($buildScript -match 'RemoveWebPlatformDefineFromIOS\(\)') 'The iOS build does not disable the Yandex Games WebGL platform.'
Require ($buildScript -match 'YandexGamesPlatform_yg') 'The iOS WebGL-platform exclusion is missing its source define.'
Require ($manifest -match '"com\.yandex\.mobileads"') 'The ads dependency is missing from the ads source manifest.'

foreach ($expected in @(
    'BuildIOSAdsForCI', 'BuildIOSNoAdsForCI', 'com.starodymov.bunker', 'com.bunkerNoads.starodymov',
    'BunkerEvolutionAdsAppIcon.png', 'BunkerEvolutionNoAdsAppIcon.png',
    'AdsMarketingVersion = "1.0.1"', 'NoAdsMarketingVersion = "1.0"',
    'AdsCandidateBuildNumber = 5', 'NoAdsCandidateBuildNumber = 2')) {
    Require ($buildScript.Contains($expected)) "BunkerBuild is missing $expected."
}
Require ($workflow -match 'ads_build_number') 'The dual iOS workflow has no ads build number.'
Require ($workflow -match 'noads_build_number') 'The dual iOS workflow has no no-ads build number.'
Require ($workflow -match 'IOS_ADS_APPSTORE_PROFILE_BASE64') 'The dual iOS workflow has no ads provisioning profile secret.'
Require ($workflow -match 'IOS_NOADS_APPSTORE_PROFILE_BASE64') 'The dual iOS workflow has no no-ads provisioning profile secret.'

$adsIconPath = 'Assets/Branding/BunkerEvolutionAdsAppIcon.png'
$noAdsIconPath = 'Assets/Branding/BunkerEvolutionNoAdsAppIcon.png'
$adsIcon = Get-PngDimensions $adsIconPath
$noAdsIcon = Get-PngDimensions $noAdsIconPath
Require ($adsIcon.Width -eq 1024 -and $adsIcon.Height -eq 1024) 'The ads App Icon is not 1024x1024.'
Require ($noAdsIcon.Width -eq 1024 -and $noAdsIcon.Height -eq 1024) 'The no-ads App Icon is not 1024x1024.'
Require ($adsIcon.ColorType -eq 2) 'The ads App Icon must be opaque RGB PNG without alpha.'
Require ($noAdsIcon.ColorType -eq 2) 'The no-ads App Icon must be opaque RGB PNG without alpha.'
$adsHash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $projectRoot $adsIconPath)).Hash
$noAdsHash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $projectRoot $noAdsIconPath)).Hash
$customerJpegPath = Join-Path $projectRoot 'Assets/diting_result_2e7614a7d62311f19a2afe9193507f5f_1 (2).jpeg'
Require (Test-Path -LiteralPath $customerJpegPath) 'The customer JPEG for the ads variant is missing.'
$customerJpegHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $customerJpegPath).Hash
Require ($customerJpegHash -eq '3174284F0FAAA48A3D8A3354AFFA8B882E34974D9976806B42ADF2587ACCDC06') 'The customer JPEG no longer matches the supplied file.'
Require ($adsHash -eq '581673EB1369F4A6B3B15784A1E8C922458F6ACDF110951BAF8E45B45F82DF79') 'The ads App Icon no longer matches the verified RGB conversion of the customer JPEG.'
Require ($noAdsHash -eq 'EC15CAC367EF9791931A6901EB75AC37530A2A0C3990FCFA02C29B76C4AE7031') 'The no-ads App Icon no longer matches the recovered previous icon.'
Require ($adsHash -ne $noAdsHash) 'The ads and no-ads App Icons are still identical.'

Write-Host "iOS variant source checks passed."
Write-Host "Localized scene entries: $($englishSceneEntries.Count); English weapon names: $($englishWeaponEntries.Count)."
Write-Host "Ads icon SHA256: $adsHash"
Write-Host "No-ads icon SHA256: $noAdsHash"
