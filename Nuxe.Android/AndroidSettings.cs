using Android.Content;

namespace Nuxe;

/// <summary>
/// SharedPreferences-backed equivalent of the desktop app's Properties.Settings.
/// </summary>
internal class AndroidSettings
{
    private const string KeyGameDir = "GameDir";
    private const string KeyManualGame = "ManualGame";
    private const string KeyUseUnpackDir = "UseUnpackDir";
    private const string KeyUnpackDir = "UnpackDir";
    private const string KeyUseUnpackFilter = "UseUnpackFilter";
    private const string KeyUnpackFilter = "UnpackFilter";
    private const string KeyUnpackOverwrite = "UnpackOverwrite";

    private readonly ISharedPreferences prefs;

    public string GameDir { get; set; }
    public string ManualGame { get; set; }
    public bool UseUnpackDir { get; set; }
    public string UnpackDir { get; set; }
    public bool UseUnpackFilter { get; set; }
    public string UnpackFilter { get; set; }
    public bool UnpackOverwrite { get; set; }

    public AndroidSettings(Context context)
    {
        prefs = context.GetSharedPreferences("nuxe", FileCreationMode.Private);
        GameDir = prefs.GetString(KeyGameDir, "") ?? "";
        ManualGame = prefs.GetString(KeyManualGame, null);
        UseUnpackDir = prefs.GetBoolean(KeyUseUnpackDir, false);
        UnpackDir = prefs.GetString(KeyUnpackDir, "") ?? "";
        UseUnpackFilter = prefs.GetBoolean(KeyUseUnpackFilter, false);
        UnpackFilter = prefs.GetString(KeyUnpackFilter, "") ?? "";
        UnpackOverwrite = prefs.GetBoolean(KeyUnpackOverwrite, false);
    }

    public void Save()
    {
        prefs.Edit()
            .PutString(KeyGameDir, GameDir)
            .PutString(KeyManualGame, ManualGame)
            .PutBoolean(KeyUseUnpackDir, UseUnpackDir)
            .PutString(KeyUnpackDir, UnpackDir)
            .PutBoolean(KeyUseUnpackFilter, UseUnpackFilter)
            .PutString(KeyUnpackFilter, UnpackFilter)
            .PutBoolean(KeyUnpackOverwrite, UnpackOverwrite)
            .Apply();
    }
}
