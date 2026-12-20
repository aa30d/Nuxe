using Coremats;
using System.IO;

namespace Nuxe;

/// <summary>
/// Android counterpart of the desktop Common class: the same assertions and binder helpers,
/// but no WPF error window (errors are shown by MainActivity instead).
/// </summary>
internal static class Common
{
    public static void AssertDirExists(string dir, string message)
    {
        if (!Directory.Exists(dir))
            throw new FriendlyException($"{message}\nPath: \"{dir}\"");
    }

    public static void AssertFileExists(string path, string message)
    {
        if (!File.Exists(path))
            throw new FriendlyException($"{message}\nPath: \"{path}\"");
    }

    public static byte[] DecryptBinderHeader(string bhdPath, BinderKeysReader binderKeys, bool expectPems, byte[] bytes)
    {
        string key;
        if (expectPems)
        {
            string dir = Path.GetDirectoryName(bhdPath);
            string keyFile = Path.GetFileName(bhdPath).Replace("Ebl.bhd", "KeyCode.pem");
            string keyPath = Path.Combine(dir, keyFile);
            AssertFileExists(keyPath, "Encryption key not found; please verify integrity for Steam games.");
            key = File.ReadAllText(keyPath);
        }
        else
        {
            key = binderKeys.ReadKey(bhdPath);
        }
        return Coremats.Crypto.Binder5.DecryptBhd(bytes, key);
    }

    public static BHD5 ReadBinderHeader(string bhdPath, BHD5.Bhd5Format bhdFormat, BinderKeysReader binderKeys, bool expectPems)
    {
        byte[] bytes = File.ReadAllBytes(bhdPath);
        if (!BHD5.Is(bytes))
            bytes = DecryptBinderHeader(bhdPath, binderKeys, expectPems, bytes);
        return BHD5.Read(bytes, bhdFormat);
    }
}
