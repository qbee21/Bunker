public static class BunkerVariant
{
#if BUNKER_ADS_SDK
    public const bool WithAds = true;
    public const string Name = "ads";
#else
    public const bool WithAds = false;
    public const string Name = "noads";
#endif
}
