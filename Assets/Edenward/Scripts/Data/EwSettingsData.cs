// Edenward - the Settings page (design document, section 19), as the design canvas draws it
// (build_settings.py there): four groups in three columns. Each setting is a set of choices or a
// bar with less and more. Change these and the canvas together.

public static class EwSettingsData
{
    public const int COUNT = 24;

    // the settings by number, for EwTablet
    public const int MAIN_ARM = 0;
    public const int DASH = 1;
    public const int VIGNETTE = 2;
    public const int SEATED = 3;
    public const int QUALITY = 4;
    public const int OTHERS_FX = 5;
    public const int NUMBERS = 6;
    public const int ALLY_TELEGRAPHS = 7;
    public const int PHOTO = 8;
    public const int TELEGRAPH_SET = 9;
    public const int FACTION_SET = 10;
    public const int TEXT_SIZE = 11;
    public const int CUE = 12;
    public const int ARROW = 13;
    public const int FOLLOW = 14;
    public const int LAYOUT = 15;
    public const int PLATES = 16;
    public const int OTHERS_PLATES = 17;
    public const int TOKEN = 18;
    public const int METER = 19;
    public const int RETICLE_SHAPE = 20;
    public const int RETICLE_SIZE = 21;
    public const int RETICLE_COLOUR = 22;
    public const int CROUCH = 23;

    /// <summary>The saved key of each, after "ew_set_".</summary>
    public static string[] Key()
    {
        return new string[]
        {
            "main_arm", "dash", "vignette", "seated", "quality", "others_fx", "numbers", "ally_tele",
            "photo", "tele_set", "faction_set", "text", "cue", "arrow", "follow",
            "layout", "plates", "others_plates", "token", "meter", "reticle_shape", "reticle_size", "reticle_colour", "crouch"
        };
    }

    public static string[] Label()
    {
        return new string[]
        {
            "MAIN ARM", "DASH STYLE", "VIGNETTE", "SEATED MODE", "QUALITY", "OTHER PLAYERS' EFFECTS", "COMBAT TEXT", "ALLY TELEGRAPHS",
            "PHOTOSENSITIVITY MODE", "TELEGRAPH COLOURS", "FACTION COLOURS", "TEXT SIZE", "TELEGRAPH SOUND",
            "ARROW TO THE CUTSCENE SCREEN", "CUTSCENE SCREEN FOLLOWS THE SPEAKER",
            "STARTING LAYOUT", "NAMEPLATE DISTANCE", "OTHER PLAYERS' NAMEPLATES", "MY ORIGIN TOKEN", "COMBAT METER",
            "RETICLE SHAPE", "RETICLE SIZE", "RETICLE COLOUR", "CROUCH DETECTION"
        };
    }

    /// <summary>The choices of each, joined by '|'. A bar's are its values, low to high.</summary>
    public static string[] Options()
    {
        return new string[]
        {
            "RIGHT|LEFT", "BLINK|SMOOTH", "ON|OFF", "OFF|ON", "LOW|MEDIUM|HIGH", "ALL|FEWER|NONE", "ON|OFF", "ON|OFF",
            "OFF|ON", "STANDARD|RED-GREEN|BLUE-YELLOW", "STANDARD|COLOUR-BLIND", "SMALL|MEDIUM|LARGE",
            "0%|10%|20%|30%|40%|50%|60%|70%|80%|90%|100%",
            "ON|OFF", "OFF|ON",
            "BODY AND HANDS|HANDS ONLY|HEAD DISPLAY", "5 M|10 M|15 M|20 M|25 M|30 M", "SHOW|HIDE", "SHOW|HIDE", "PERSONAL|PARTY|OFF",
            "DOT|RING|CROSS", "SMALL|MEDIUM|LARGE", "CREAM|GOLD|BLUE", "OFF|DEEP|MEDIUM|LIGHT"
        };
    }

    /// <summary>Which choice each starts on.</summary>
    public static int[] Default()
    {
        return new int[] { 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 1, 8, 0, 0, 0, 2, 0, 0, 0, 1, 1, 0, 2 };
    }

    /// <summary>True for a bar with less and more, false for a set of choices.</summary>
    public static bool[] Bar()
    {
        return new bool[]
        {
            false, false, false, false, false, false, false, false,
            false, false, false, false, true, false, false,
            false, true, false, false, false, false, false, false, false
        };
    }

    /// <summary>A short line beside the name, or nothing.</summary>
    public static string[] Hint()
    {
        return new string[]
        {
            "Its wheel, trigger and weapon", "", "Darkens the edges in fast movement", "", "How much of an ability's effect is drawn", "Their abilities' effects and sounds", "Your own numbers only", "",
            "No flashes and no pops", "", "", "", "", "", "",
            "", "", "", "", "", "", "", "",
            "How low the head must go for the Shade to vanish"
        };
    }

    /// <summary>Which column (0 to 2) and group each sits in: Comfort, Effects, Accessibility, Interface.</summary>
    public static int[] Group()
    {
        return new int[] { 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 3, 3, 2 };
    }

    /// <summary>
    /// What the game does with each now: 1 it works, 0 it waits for its system. The words say what it
    /// waits for, and a choice that waits on its own is listed in Unbuilt.
    /// </summary>
    public static bool[] Built()
    {
        return new bool[]
        {
            true, true, false, false, true, true, true, false,
            true, true, false, false, false, false, false,
            true, true, false, false, true, true, true, true, true
        };
    }

    public static string[] Waits()
    {
        return new string[]
        {
            "", "", "COMES WITH THE VR COMFORT PASS", "COMES WITH THE VR COMFORT PASS", "", "", "", "COMES WITH SYNC",
            "", "", "COMES WITH FACTIONS", "COMES WITH THE INTERFACE TEXT PASS", "COMES WITH SOUND", "COMES WITH THE CINEMATIC SCREEN", "COMES WITH THE CINEMATIC SCREEN",
            "", "", "COMES WITH SYNC", "COMES WITH ORIGINS", "", "", "", "", ""
        };
    }

    /// <summary>One choice that waits for its system while the rest of its setting works: setting * 8 + choice.</summary>
    public static int[] Unbuilt()
    {
        // the party meter waits for sync; hands only waits for each part's own anchor
        return new int[] { METER * 8 + 1, LAYOUT * 8 + 1 };
    }
}
