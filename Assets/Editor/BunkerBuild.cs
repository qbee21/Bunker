using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BunkerBuild
{
    public const string AdsBundleId = "com.starodymov.bunker";
    public const string NoAdsBundleId = "com.bunkerNoads.starodymov";
    public const string AdsMarketingVersion = "1.0.1";
    public const string NoAdsMarketingVersion = "1.0";
    public const int AdsCandidateBuildNumber = 5;
    public const int NoAdsCandidateBuildNumber = 2;
    public const string AdsIconPath = "Assets/Branding/BunkerEvolutionAdsAppIcon.png";
    public const string NoAdsIconPath = "Assets/Branding/BunkerEvolutionNoAdsAppIcon.png";

    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string AdsDevelopmentProfileUuid = "b9219d75-35d1-4d2b-bc8c-283599803a29";
    const string NoAdsDevelopmentProfileUuid = "5ad1faa2-f208-4e4a-939d-d5a7391bbd72";

    enum IOSVariant { Ads, NoAds }

    [InitializeOnLoadMethod]
    static void FirstOpen()
    {
        if (SessionState.GetBool("BunkerConfigured", false)) return;
        SessionState.SetBool("BunkerConfigured", true);
        EditorApplication.delayCall += Configure;
    }

    [MenuItem("Bunker/Configure project")]
    public static void Configure()
    {
        PlayerSettings.companyName = "StarodymovGames";
        PlayerSettings.productName = "Bunker Evolution";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.iOS.targetOSVersionString = "15.0";
        PlayerSettings.iOS.applicationDisplayName = "Bunker Evolution";
        PlayerSettings.iOS.requiresFullScreen = true;
        PlayerSettings.statusBarHidden = true;
        PlayerSettings.iOS.appleDeveloperTeamID = "CFG7FY3R8S";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.WebGL.template = "PROJECT:YandexGames";

        UnityEngine.Object settings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
        if (settings != null)
        {
            SerializedObject player = new SerializedObject(settings);
            SerializedProperty input = player.FindProperty("activeInputHandler");
            if (input != null) input.intValue = 1;
            player.ApplyModifiedPropertiesWithoutUndo();
        }

        RenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
        if (pipeline != null)
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Bunker/Build Windows")]
    public static void BuildWindows() { Build(BuildTarget.StandaloneWindows64, "Builds/Windows/BunkerDefense.exe"); }

    [MenuItem("Bunker/Build WebGL")]
    public static void BuildWebGL() { Build(BuildTarget.WebGL, "Builds/WebGL"); }

    [MenuItem("Bunker/Build iOS/Ads Xcode project")]
    public static void BuildIOSAds() { BuildIOS(IOSVariant.Ads, "Builds/iOS-ads"); }

    [MenuItem("Bunker/Build iOS/No Ads Xcode project")]
    public static void BuildIOSNoAds() { BuildIOS(IOSVariant.NoAds, "Builds/iOS-noads"); }

    public static void BuildIOSAdsForCI() { BuildIOS(IOSVariant.Ads, "Builds/iOS-ads"); }
    public static void BuildIOSNoAdsForCI() { BuildIOS(IOSVariant.NoAds, "Builds/iOS-noads"); }

    // Kept to make old automation fail clearly instead of silently exporting the wrong app.
    public static void BuildIOSForCI()
    {
        string value = Environment.GetEnvironmentVariable("BUNKER_IOS_VARIANT");
        if (string.Equals(value, "ads", StringComparison.OrdinalIgnoreCase)) { BuildIOSAdsForCI(); return; }
        if (string.Equals(value, "noads", StringComparison.OrdinalIgnoreCase)) { BuildIOSNoAdsForCI(); return; }
        throw new InvalidOperationException("Set BUNKER_IOS_VARIANT=ads or noads, or call an explicit BunkerBuild iOS method.");
    }

    static void BuildIOS(IOSVariant variant, string path)
    {
        Configure();
        bool withAds = variant == IOSVariant.Ads;
        bool commandLineWithAds = HasExtraScriptingDefine("BUNKER_ADS_SDK");
        if (commandLineWithAds != withAds)
        {
            string requirement = withAds
                ? "Launch Unity with -extraScriptingDefines BUNKER_ADS_SDK for the ads build."
                : "Launch Unity without BUNKER_ADS_SDK for the no-ads build.";
            throw new InvalidOperationException("Wrong requested iOS variant. " + requirement);
        }
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            throw new InvalidOperationException("iOS Build Support is not installed in this Unity editor.");

        int buildNumber = ReadBuildNumber(variant);
        ValidateLocalization();
        IOSSettingsSnapshot previous = IOSSettingsSnapshot.Capture();
        try
        {
            ConfigureIOS(variant, buildNumber);
            PrepareBuildDirectory(path);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("iOS Xcode export failed: " + report.summary.result);
            ValidateIOSExport(path, variant, buildNumber);
            Debug.Log("Bunker iOS " + (withAds ? "ads" : "no-ads") + " export OK: " + Path.GetFullPath(path));
        }
        finally
        {
            previous.Restore();
            AssetDatabase.SaveAssets();
        }
    }

    static void ConfigureIOS(IOSVariant variant, int buildNumber)
    {
        bool withAds = variant == IOSVariant.Ads;
        string bundleId = withAds ? AdsBundleId : NoAdsBundleId;
        string iconPath = withAds ? AdsIconPath : NoAdsIconPath;
        string profileUuid = withAds ? AdsDevelopmentProfileUuid : NoAdsDevelopmentProfileUuid;
        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
        if (icon == null) throw new FileNotFoundException("iOS icon source is missing", iconPath);

        PlayerSettings.bundleVersion = withAds ? AdsMarketingVersion : NoAdsMarketingVersion;
        PlayerSettings.iOS.buildNumber = buildNumber.ToString();
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, bundleId);
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
        PlayerSettings.iOS.iOSManualProvisioningProfileID = profileUuid;
        RemoveWebPlatformDefineFromIOS();
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.iOS, new[] { icon });
        SetIOSPlatformIcons(icon);
    }

    static void RemoveWebPlatformDefineFromIOS()
    {
        NamedBuildTarget ios = NamedBuildTarget.FromBuildTargetGroup(BuildTargetGroup.iOS);
        string[] defines = PlayerSettings.GetScriptingDefineSymbols(ios)
            .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        string filtered = string.Join(";", defines.Where(value =>
            !string.Equals(value.Trim(), "YandexGamesPlatform_yg", StringComparison.Ordinal)));
        PlayerSettings.SetScriptingDefineSymbols(ios, filtered);
    }

    static void SetIOSPlatformIcons(Texture2D icon)
    {
        PlatformIconKind[] kinds = PlayerSettings.GetSupportedIconKindsForPlatform(BuildTargetGroup.iOS);
        if (kinds == null || kinds.Length == 0)
            throw new InvalidOperationException("Unity did not report any iOS App Icon kinds.");
        foreach (PlatformIconKind kind in kinds)
        {
            PlatformIcon[] slots = PlayerSettings.GetPlatformIcons(BuildTargetGroup.iOS, kind);
            if (slots == null || slots.Length == 0) continue;
            foreach (PlatformIcon slot in slots) slot.SetTexture(icon);
            PlayerSettings.SetPlatformIcons(BuildTargetGroup.iOS, kind, slots);
        }
    }

    static int ReadBuildNumber(IOSVariant variant)
    {
        string value = CommandLineValue("-bunkerBuildNumber");
        if (string.IsNullOrEmpty(value))
            value = (variant == IOSVariant.Ads ? AdsCandidateBuildNumber : NoAdsCandidateBuildNumber).ToString();
        int number;
        if (!int.TryParse(value, out number) || number < 1)
            throw new InvalidOperationException("-bunkerBuildNumber must be a positive integer.");
        return number;
    }

    static string CommandLineValue(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    static bool HasExtraScriptingDefine(string expected)
    {
        string[] args = Environment.GetCommandLineArgs();
        const string key = "-extraScriptingDefines";
        for (int i = 0; i < args.Length; i++)
        {
            string value = null;
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                value = args[i + 1];
            else if (args[i].StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
                value = args[i].Substring(key.Length + 1);
            if (string.IsNullOrEmpty(value)) continue;
            if (value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Any(symbol => string.Equals(symbol.Trim(), expected, StringComparison.Ordinal))) return true;
        }
        return false;
    }

    static void PrepareBuildDirectory(string relativePath)
    {
        string buildsRoot = Path.GetFullPath("Builds") + Path.DirectorySeparatorChar;
        string fullPath = Path.GetFullPath(relativePath);
        if (!fullPath.StartsWith(buildsRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Refusing to clean an iOS output outside Builds: " + fullPath);
        if (Directory.Exists(fullPath)) Directory.Delete(fullPath, true);
        Directory.CreateDirectory(fullPath);
    }

    static void ValidateLocalization()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool closeWhenFinished = !scene.IsValid() || !scene.isLoaded;
        if (closeWhenFinished) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            ValidateLocalization(scene);
        }
        finally
        {
            if (closeWhenFinished) EditorSceneManager.CloseScene(scene, true);
        }
    }

    static void ValidateLocalization(Scene scene)
    {
        LocalText[] localized = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<LocalText>(true)).ToArray();
        if (localized.Length == 0) throw new InvalidOperationException("No LocalText components found in the game scene.");
        foreach (LocalText item in localized)
        {
            if (item.view == null) throw new InvalidOperationException("LocalText has no Text target: " + HierarchyPath(item.transform));
            if (string.IsNullOrWhiteSpace(item.ru) || string.IsNullOrWhiteSpace(item.en))
                throw new InvalidOperationException("LocalText has an empty translation: " + HierarchyPath(item.transform));
            if (ContainsCyrillic(item.en))
                throw new InvalidOperationException("English LocalText contains Cyrillic: " + HierarchyPath(item.transform));
            if (LocalText.Pick(item.ru, item.en) == null)
                throw new InvalidOperationException("LocalText selection failed: " + HierarchyPath(item.transform));
        }

        Transform language = FindTransform(scene, "Language");
        if (language == null || !language.gameObject.activeSelf)
            throw new InvalidOperationException("The Русский / English switch is missing or disabled.");
        Text languageLabel = language.GetComponentInChildren<Text>(true);
        if (languageLabel == null || languageLabel.text != "Русский / English")
            throw new InvalidOperationException("The language switch label must be 'Русский / English'.");

        HashSet<string> runtimeText = new HashSet<string>
        {
            "Coins", "Wave", "Record", "Upgrade0Label", "Upgrade1Label", "Upgrade2Label", "Upgrade3Label",
            "Upgrade4Label", "Upgrade5Label", "Upgrade6Label", "Upgrade7Label", "DailyLabel", "ExtendLabel",
            "Food", "Enemies", "RewardFoodLabel", "LanguageLabel", "AlliedUnitLimitNotice"
        };
        string[] runtimeControls = { "Food" };
        string[] retiredControls = { "RewardButton", "RewardExtension", "RewardWeapon", "Telegram", "Authorize", "ad_Button" };
        foreach (Text text in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Text>(true)))
        {
            if (!ContainsCyrillic(text.text) || text.GetComponent<LocalText>() != null || runtimeText.Contains(text.gameObject.name)) continue;
            if (runtimeControls.Any(name => HasAncestor(text.transform, name))) continue;
            if (retiredControls.Any(name => HasAncestor(text.transform, name))) continue;
            throw new InvalidOperationException("Visible Text contains unlocalized Cyrillic: " + HierarchyPath(text.transform));
        }

        foreach (string guid in AssetDatabase.FindAssets("t:WeaponData"))
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            WeaponData weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(assetPath);
            if (weapon == null || string.IsNullOrWhiteSpace(weapon.titleEn) || ContainsCyrillic(weapon.titleEn))
                throw new InvalidOperationException("Weapon has no valid English title: " + assetPath);
        }
    }

    static Transform FindTransform(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
        return null;
    }

    static bool HasAncestor(Transform value, string name)
    {
        for (Transform current = value; current != null; current = current.parent)
            if (current.name == name) return true;
        return false;
    }

    static bool ContainsCyrillic(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        foreach (char character in value)
            if (character >= '\u0400' && character <= '\u04ff') return true;
        return false;
    }

    static string HierarchyPath(Transform value)
    {
        string path = value.name;
        for (Transform parent = value.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
        return path;
    }

    static void ValidateIOSExport(string path, IOSVariant variant, int buildNumber)
    {
        bool withAds = variant == IOSVariant.Ads;
        string bundleId = withAds ? AdsBundleId : NoAdsBundleId;
        string marketingVersion = withAds ? AdsMarketingVersion : NoAdsMarketingVersion;
        string iconPath = withAds ? AdsIconPath : NoAdsIconPath;
        string pbxPath = Path.Combine(path, "Unity-iPhone.xcodeproj", "project.pbxproj");
        string plistPath = Path.Combine(path, "Info.plist");
        string storeIcon = Path.Combine(path, "Unity-iPhone", "Images.xcassets", "AppIcon.appiconset", "Icon-Store-1024.png");
        if (!File.Exists(pbxPath) || !File.Exists(plistPath) || !File.Exists(storeIcon))
            throw new InvalidOperationException("The iOS Xcode export is incomplete: " + Path.GetFullPath(path));
        if (!File.ReadAllText(pbxPath).Contains(bundleId))
            throw new InvalidOperationException("Exported Xcode project has the wrong Bundle ID; expected " + bundleId);
        string plist = File.ReadAllText(plistPath);
        if (!plist.Contains("<string>" + marketingVersion + "</string>") || !plist.Contains("<string>" + buildNumber + "</string>"))
            throw new InvalidOperationException("Exported Info.plist has the wrong version or build number.");
        ValidateIconPixels(iconPath, withAds ? NoAdsIconPath : AdsIconPath, storeIcon);

        bool hasYandexBridge = Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
            .Any(file => Path.GetFileName(file).IndexOf("YMAUnity", StringComparison.OrdinalIgnoreCase) >= 0
                || Path.GetFileName(file).IndexOf("YandexMobileAds", StringComparison.OrdinalIgnoreCase) >= 0);
        if (withAds && !hasYandexBridge)
            throw new InvalidOperationException("Ads export does not contain the Yandex Mobile Ads bridge.");
        if (!withAds && hasYandexBridge)
            throw new InvalidOperationException("No-ads export still contains Yandex Mobile Ads files. Remove com.yandex.mobileads before launching Unity.");

        File.WriteAllLines(Path.Combine(path, "BunkerBuildVariant.txt"), new[]
        {
            "variant=" + (withAds ? "ads" : "noads"),
            "bundle_id=" + bundleId,
            "marketing_version=" + marketingVersion,
            "build_number=" + buildNumber,
            "icon_source=" + iconPath,
            "yandex_ads_bridge=" + hasYandexBridge
        });
    }

    static void ValidateIconPixels(string sourcePath, string otherVariantPath, string exportedPath)
    {
        Texture2D source = LoadImage(sourcePath);
        Texture2D otherVariant = LoadImage(otherVariantPath);
        Texture2D exported = LoadImage(exportedPath);
        try
        {
            if (source.width != 1024 || source.height != 1024 || otherVariant.width != 1024 || otherVariant.height != 1024
                || exported.width != 1024 || exported.height != 1024)
                throw new InvalidOperationException("App Store icons must be 1024x1024.");
            float selectedDifference = MeanRgbDifference(source, exported);
            float otherDifference = MeanRgbDifference(otherVariant, exported);
            if (selectedDifference > 12f || selectedDifference >= otherDifference)
                throw new InvalidOperationException("Exported App Icon does not match the selected variant source " + sourcePath
                    + " (selected difference " + selectedDifference.ToString("0.00")
                    + ", other variant difference " + otherDifference.ToString("0.00") + ").");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(source);
            UnityEngine.Object.DestroyImmediate(otherVariant);
            UnityEngine.Object.DestroyImmediate(exported);
        }
    }

    static float MeanRgbDifference(Texture2D expected, Texture2D actual)
    {
        Color32[] expectedPixels = expected.GetPixels32();
        Color32[] actualPixels = actual.GetPixels32();
        if (expectedPixels.Length != actualPixels.Length)
            throw new InvalidOperationException("Exported icon size differs from its source.");
        long difference = 0;
        for (int i = 0; i < expectedPixels.Length; i++)
        {
            difference += Math.Abs(expectedPixels[i].r - actualPixels[i].r);
            difference += Math.Abs(expectedPixels[i].g - actualPixels[i].g);
            difference += Math.Abs(expectedPixels[i].b - actualPixels[i].b);
        }
        return difference / (expectedPixels.Length * 3f);
    }

    static Texture2D LoadImage(string path)
    {
        Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
        {
            UnityEngine.Object.DestroyImmediate(texture);
            throw new InvalidOperationException("Could not decode image: " + path);
        }
        return texture;
    }

    static void Build(BuildTarget target, string path)
    {
        Configure();
        BuildTargetGroup group = target == BuildTarget.WebGL ? BuildTargetGroup.WebGL : BuildTargetGroup.Standalone;
        if (!BuildPipeline.IsBuildTargetSupported(group, target))
        {
            EditorUtility.DisplayDialog("Bunker", "Install the build support module in Unity Hub: " + target, "OK");
            return;
        }
        Directory.CreateDirectory(target == BuildTarget.WebGL ? path : Path.GetDirectoryName(path));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path,
            target = target,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Build failed: " + report.summary.result);
        if (target == BuildTarget.WebGL && report.summary.totalSize > 50UL * 1024 * 1024)
            Debug.LogWarning("WebGL build exceeds 50 MB.");
    }

    sealed class IOSSettingsSnapshot
    {
        string bundleId;
        string version;
        string buildNumber;
        string profileId;
        bool automaticSigning;
        Texture2D[] icons;
        IOSPlatformIconSnapshot[] platformIcons;
        string scriptingDefines;

        public static IOSSettingsSnapshot Capture()
        {
            return new IOSSettingsSnapshot
            {
                bundleId = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.iOS),
                version = PlayerSettings.bundleVersion,
                buildNumber = PlayerSettings.iOS.buildNumber,
                profileId = PlayerSettings.iOS.iOSManualProvisioningProfileID,
                automaticSigning = PlayerSettings.iOS.appleEnableAutomaticSigning,
                icons = PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.iOS),
                platformIcons = IOSPlatformIconSnapshot.Capture(),
                scriptingDefines = PlayerSettings.GetScriptingDefineSymbols(
                    NamedBuildTarget.FromBuildTargetGroup(BuildTargetGroup.iOS))
            };
        }

        public void Restore()
        {
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, bundleId);
            PlayerSettings.bundleVersion = version;
            PlayerSettings.iOS.buildNumber = buildNumber;
            PlayerSettings.iOS.iOSManualProvisioningProfileID = profileId;
            PlayerSettings.iOS.appleEnableAutomaticSigning = automaticSigning;
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.iOS, icons);
            IOSPlatformIconSnapshot.Restore(platformIcons);
            PlayerSettings.SetScriptingDefineSymbols(
                NamedBuildTarget.FromBuildTargetGroup(BuildTargetGroup.iOS), scriptingDefines);
        }
    }

    sealed class IOSPlatformIconSnapshot
    {
        public PlatformIconKind kind;
        public Texture2D[][] textures;

        public static IOSPlatformIconSnapshot[] Capture()
        {
            PlatformIconKind[] kinds = PlayerSettings.GetSupportedIconKindsForPlatform(BuildTargetGroup.iOS);
            if (kinds == null) return new IOSPlatformIconSnapshot[0];
            return kinds.Select(value => new IOSPlatformIconSnapshot
            {
                kind = value,
                textures = PlayerSettings.GetPlatformIcons(BuildTargetGroup.iOS, value)
                    .Select(slot => slot.GetTextures()).ToArray()
            }).ToArray();
        }

        public static void Restore(IOSPlatformIconSnapshot[] snapshots)
        {
            if (snapshots == null) return;
            foreach (IOSPlatformIconSnapshot snapshot in snapshots)
            {
                PlatformIcon[] slots = PlayerSettings.GetPlatformIcons(BuildTargetGroup.iOS, snapshot.kind);
                if (slots.Length != snapshot.textures.Length) continue;
                for (int i = 0; i < slots.Length; i++) slots[i].SetTextures(snapshot.textures[i]);
                PlayerSettings.SetPlatformIcons(BuildTargetGroup.iOS, snapshot.kind, slots);
            }
        }
    }
}
