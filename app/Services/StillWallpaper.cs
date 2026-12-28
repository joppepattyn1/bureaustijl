using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Bureaustijl.Live;

namespace Bureaustijl.Services
{
    /// <summary>Maakt van een vaste achtergrond een afbeelding op de maat van het scherm.</summary>
    static class StillWallpaper
    {
        const string Edition = "1"; // verhogen als een tekening verandert, dan wordt de afbeelding opnieuw gemaakt
        static readonly string Folder = Path.Combine(Settings.Folder, "achtergronden");

        public static BitmapSource Picture(string id, int w, int h)
        {
            var image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, StillArt.Render(id, w, h), w * 4);
            image.Freeze();
            return image;
        }

        /// <summary>Mag buiten de hoofdthread draaien. Geeft het pad van de afbeelding.</summary>
        public static string Make(string id, int w, int h)
        {
            var path = Path.Combine(Folder, $"{id}-{w}x{h}-{Edition}.png");
            if (File.Exists(path)) return path;
            Directory.CreateDirectory(Folder);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(Picture(id, w, h)));
            var part = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".tmp");
            using (var f = File.Create(part)) png.Save(f);
            if (File.Exists(path)) File.Delete(part); else File.Move(part, path);
            return path;
        }

        /// <summary>Welke vaste achtergrond is dit bestand? Null als het een eigen foto is.</summary>
        public static string IdOf(string path)
        {
            if (string.IsNullOrEmpty(path) || !string.Equals(Path.GetDirectoryName(path), Folder, StringComparison.OrdinalIgnoreCase)) return null;
            var id = Path.GetFileName(path).Split('-')[0];
            return Array.Exists(StillArt.All, x => x.Id == id) ? id : null;
        }

        /// <summary>Gooit de zelfgemaakte afbeeldingen weg die op geen enkel scherm meer staan.</summary>
        public static void Clean(IEnumerable<string> used)
        {
            var keep = new HashSet<string>(used, StringComparer.OrdinalIgnoreCase);
            foreach (var p in Settings.Current.Original.Wallpapers.Values) keep.Add(p);
            if (!Directory.Exists(Folder)) return;
            foreach (var file in Directory.GetFiles(Folder, "*.png"))
                if (!keep.Contains(file)) try { File.Delete(file); } catch (Exception) { /* nog in gebruik: volgende keer */ }
        }
    }
}
