using System.Text.RegularExpressions;

namespace Mousy.Desktop.ViewModels;

/// <summary>Product pictures shipped in Assets/Devices, one per model, named after it ("WLMOUSE Beast Miao" is WLMOUSE-Beast-Miao.png).</summary>
internal static partial class DevicePictures
{
    private const string Folder = "Assets/Devices";

    /// <summary>The receiver's own picture ("WLMOUSE-Beast-Miao-Receiver.png").</summary>
    public static Uri? OfReceiver(string modelName) => Of(modelName + " Receiver");

    public static Uri? Of(string modelName)
    {
        string fileName = NonAlphanumeric().Replace(modelName, "-").Trim('-') + ".png";
        // The pictures are git-ignored (vendor copyright, personal build only), so a build may have none.
        return File.Exists(Path.Combine(AppContext.BaseDirectory, Folder, fileName))
            ? new Uri($"ms-appx:///{Folder}/{fileName}")
            : null;
    }

    [GeneratedRegex("[^A-Za-z0-9]+")]
    private static partial Regex NonAlphanumeric();
}
