using Android.Content;
using Android.Content.Res;

namespace Nuxe;

/// <summary>
/// Extracts the bundled res/ directory (GameConfigs + BinderKeys, packaged as Android assets)
/// into the app's internal files directory on first launch (or when the format version changes).
/// </summary>
internal static class ResInstaller
{
    // Bump this whenever the contents of dist/res change so existing installs re-extract.
    private const string ResFormatVersion = "1";

    public static string Install(Context context)
    {
        string resDir = Path.Combine(context.FilesDir.AbsolutePath, "res");
        string marker = Path.Combine(resDir, ".version");
        if (File.Exists(marker) && File.ReadAllText(marker) == ResFormatVersion)
            return resDir;

        if (Directory.Exists(resDir))
            Directory.Delete(resDir, true);
        CopyEntry(context.Assets, "res", resDir);
        File.WriteAllText(marker, ResFormatVersion);
        return resDir;
    }

    private static void CopyEntry(AssetManager assets, string assetPath, string destPath)
    {
        string[] children = assets.List(assetPath);
        if (children == null || children.Length == 0)
        {
            // Not a directory (Android assets don't contain empty directories), so it's a file
            using var source = assets.Open(assetPath);
            using var target = File.Create(destPath);
            source.CopyTo(target);
        }
        else
        {
            Directory.CreateDirectory(destPath);
            foreach (string child in children)
                CopyEntry(assets, $"{assetPath}/{child}", Path.Combine(destPath, child));
        }
    }
}
