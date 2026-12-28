using System.IO;
using System.Windows.Media.Imaging;

namespace RE4RSaveManager;

sealed class ThumbnailService(ArchiveStore lib)
{
    readonly Dictionary<int, BitmapImage> pics = new();
    readonly HashSet<int> missingPictures = new();
    public BitmapImage? Photo(int? n)
    {
        if (n is not int id)
            return null;
        if (missingPictures.Contains(id))
            return null;
        if (!pics.TryGetValue(id, out var image))
            try
            {
                using var s = new MemoryStream(lib.Picture(id));
                image = new();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = s;
                image.EndInit();
                image.Freeze();
                pics[id] = image;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or NotSupportedException or ArgumentException or FormatException or System.Runtime.InteropServices.COMException)
            {
                Diagnostics.Current?.Record(Operation.Thumbnail, ex);
                missingPictures.Add(id);
                return null;
            }
        return image;
    }
}
