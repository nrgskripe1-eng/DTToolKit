#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DTToolKit.Services.NvidiaProfileInspector
{
    public sealed record BundledNvidiaProfileFile(string DisplayName, string FullPath);

    /// <summary>
    /// Lists bundled .nip files under assets/NvidiaProfiles so they can be picked from a
    /// gallery or loaded directly from disk.
    /// </summary>
    public static class NvidiaProfileGalleryService
    {
        public static IReadOnlyList<BundledNvidiaProfileFile> GetBundledProfiles()
        {
            string galleryDirectory = Path.Combine(AppContext.BaseDirectory, "assets", "NvidiaProfiles");
            if (!Directory.Exists(galleryDirectory))
            {
                return Array.Empty<BundledNvidiaProfileFile>();
            }

            return Directory.EnumerateFiles(galleryDirectory, "*.nip", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .Select(path => new BundledNvidiaProfileFile(Path.GetFileNameWithoutExtension(path), path))
                .ToList();
        }
    }
}
