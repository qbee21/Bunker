# iOS dual-build release notes

The manual `iOS dual IPA` workflow exports and validates two independent Unity
variants. It never uploads anything to TestFlight or App Store Connect.

| Variant | Unity entry point | Bundle ID | Version | Ads | Icon |
| --- | --- | --- | --- | --- | --- |
| Ads | `BunkerBuild.BuildIOSAdsForCI` | `com.starodymov.bunker` | `1.0.1` | Yandex Mobile Ads enabled | `BunkerEvolutionAdsAppIcon.png` |
| No ads | `BunkerBuild.BuildIOSNoAdsForCI` | `com.bunkerNoads.starodymov` | `1.0` | Yandex package and compile symbol removed | `BunkerEvolutionNoAdsAppIcon.png` |

The customer screenshots confirm the last App Store Connect submissions as Ads
`1.0.1 (4)` and No Ads `1.0 (1)`. The next builds are therefore Ads 5 and No Ads
2, while each app keeps its existing marketing version.

## Required GitHub secrets

Do not commit certificates, profiles, passwords, API keys, or tokens.

| Secret | Value |
| --- | --- |
| `UNITY_LICENSE` | Activated Unity `.ulf` license content for the CI account. |
| `UNITY_EMAIL` and `UNITY_PASSWORD` | Unity Personal account, if that licensing mode is used. |
| `UNITY_SERIAL` | Unity Pro serial, only if Pro licensing is used. |
| `APPLE_TEAM_ID` | Apple Developer Team ID. |
| `IOS_DISTRIBUTION_P12_BASE64` | Base64-encoded Apple Distribution `.p12`. |
| `IOS_DISTRIBUTION_P12_PASSWORD` | Password for the `.p12`. |
| `IOS_ADS_APPSTORE_PROFILE_BASE64` | App Store profile for `com.starodymov.bunker`; the legacy `IOS_APPSTORE_PROFILE_BASE64` is accepted as a fallback. |
| `IOS_NOADS_APPSTORE_PROFILE_BASE64` | App Store profile for `com.bunkerNoads.starodymov`. |
| `KEYCHAIN_PASSWORD` | Disposable password for the temporary CI keychain. |

Profiles are decoded only in the signing job. The workflow verifies each
profile's application identifier against its variant before archiving. The
repository currently has only the legacy profile secret; add the No Ads profile
under `IOS_NOADS_APPSTORE_PROFILE_BASE64` before requesting signed output.

## Run on GitHub Actions

After committing and pushing the reviewed changes, run an unsigned validation
first:

```bash
gh workflow run ios-ipa.yml \
  -f ads_build_number=5 \
  -f noads_build_number=2 \
  -f sign_ipa=false
```

When both unsigned Xcode device builds pass and both distribution profiles
are present, repeat with `sign_ipa=true`. Expected signed outputs are:

- `BunkerEvolution-Ads.ipa` and `BunkerEvolution-Ads.xcarchive`
- `BunkerEvolution-NoAds.ipa` and `BunkerEvolution-NoAds.xcarchive`

The workflow uses macOS 26 and verifies Xcode 26 or newer. It uploads the two
variants under distinct artifact names so they cannot be confused.

## Local Mac export

Use a clean checkout because the No Ads export temporarily removes the Yandex
package from `Packages/manifest.json` and its dependency closure from
`Packages/packages-lock.json`. The workflow contains the canonical commands.

Ads Unity export:

```bash
/Applications/Unity/Hub/Editor/6000.0.78f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" \
  -buildTarget iOS \
  -extraScriptingDefines=BUNKER_ADS_SDK \
  -executeMethod BunkerBuild.BuildIOSAdsForCI \
  -bunkerBuildNumber 5 \
  -logFile Builds/iOS-ads-unity.log
```

No Ads Unity export, in a separate clean checkout:

```bash
jq 'del(.dependencies["com.yandex.mobileads"])' Packages/manifest.json > Packages/manifest.tmp
mv Packages/manifest.tmp Packages/manifest.json
jq 'del(.dependencies["com.yandex.mobileads"], .dependencies["com.google.external-dependency-manager"], .dependencies["com.yandex.mobileads.appmetrica.adrevenue.adapter"])' Packages/packages-lock.json > Packages/packages-lock.tmp
mv Packages/packages-lock.tmp Packages/packages-lock.json
/Applications/Unity/Hub/Editor/6000.0.78f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" \
  -buildTarget iOS \
  -executeMethod BunkerBuild.BuildIOSNoAdsForCI \
  -bunkerBuildNumber 2 \
  -logFile Builds/iOS-noads-unity.log
```

The validated Xcode exports are `Builds/iOS-ads` and `Builds/iOS-noads`.
Install the matching App Store profile, set `IOS_XCODE_PROJECT`, optional
`IOS_XCODE_WORKSPACE`, `IOS_EXPORT_PATH`, `IOS_BUNDLE_ID`, `IOS_PROFILE_NAME`,
`IOS_ARTIFACT_BASENAME`, and `APPLE_TEAM_ID`, then run:

```bash
bundle exec fastlane ios build_ipa
```

For Ads, run `pod install --project-directory=Builds/iOS-ads` first and point
`IOS_XCODE_WORKSPACE` at the generated workspace. For No Ads, leave that variable
unset and archive the generated Xcode project directly.

## What the build validates

Unity fails the export if the language switch or an English translation is
missing, if visible scene text contains unapproved Russian text, or if weapon
names are incomplete. After export it verifies Bundle ID, version, build number,
the exact selected icon, and Yandex framework presence (Ads) or absence (No Ads).
The macOS jobs additionally compile unsigned device targets; signing jobs verify the
embedded provisioning profile and final IPA signature.
