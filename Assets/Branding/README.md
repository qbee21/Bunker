# iOS app icons

These are source assets consumed by `BunkerBuild`; do not replace them in an
exported Xcode project because Unity regenerates that project.

| Variant | Source and source SHA-256 | Unity icon and SHA-256 |
| --- | --- | --- |
| Ads | `Assets/diting_result_2e7614a7d62311f19a2afe9193507f5f_1 (2).jpeg`, supplied by the customer on 2026-12-08; `3174284F0FAAA48A3D8A3354AFFA8B882E34974D9976806B42ADF2587ACCDC06` | `BunkerEvolutionAdsAppIcon.png`, decoded without pixel changes; `581673EB1369F4A6B3B15784A1E8C922458F6ACDF110951BAF8E45B45F82DF79` |
| No ads | Previous compiled App Store icon recovered byte-for-byte from `Builds/GitHub-iOS-6-artifact/Builds/iOS/Unity-iPhone/Images.xcassets/AppIcon.appiconset/Icon-Store-1024.png`; `EC15CAC367EF9791931A6901EB75AC37530A2A0C3990FCFA02C29B76C4AE7031` | `BunkerEvolutionNoAdsAppIcon.png`; same SHA-256 as the recovered source |

Both PNG files are 1024 x 1024, RGB, and have no alpha channel. The build
validator compares the exported 1024 icon against both variant sources with a
small encoding tolerance, so a shared or overridden icon fails the build.

The customer supplied the Ads artwork specifically for this application
variant. No separate stock or third-party licence was provided; retain the
customer's rights confirmation with the release records.
