using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bureaustijl.Services
{
    /// <summary>
    /// Geeft een map een gekleurd pictogram met een desktop.ini, zoals Windows dat zelf ook doet. Wat er eerst stond
    /// wordt bewaard, zodat de map precies zo terug kan.
    /// </summary>
    static class FolderColors
    {
        const FileAttributes HiddenSystem = FileAttributes.Hidden | FileAttributes.System;
        static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 256 };

        public static readonly (string Name, uint Color)[] Choices =
        {
            ("Rood", 0xFFE5484D), ("Oranje", 0xFFF08A24), ("Geel", 0xFFF2C230), ("Groen", 0xFF3FAE5A), ("Turquoise", 0xFF22A6A1),
            ("Blauw", 0xFF2F7FE0), ("Paars", 0xFF8A4FD3), ("Roze", 0xFFF0709F), ("Bruin", 0xFF9A6A47), ("Grijs", 0xFF7D8794), ("Zwart", 0xFF2B2F38),
        };

        static Dictionary<string, FolderBackup> Saved => Settings.Current.Folders;

        /// <summary>Waarom deze map niet mag, of null als het wel mag.</summary>
        public static string Refuse(string folder)
        {
            folder = Path.GetFullPath(folder).TrimEnd('\\');
            if (Path.GetPathRoot(folder + "\\").TrimEnd('\\') == folder) return "Een hele schijf kan geen kleur krijgen. Kies een map.";
            foreach (var special in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                var own = Environment.GetFolderPath(special);
                if (own.Length > 0 && (folder + "\\").StartsWith(own + "\\", StringComparison.OrdinalIgnoreCase)) return "Dit is een map van Windows of een programma. Kies een van je eigen mappen.";
            }
            return null;
        }

        public static void Set(string folder, uint color)
        {
            folder = Path.GetFullPath(folder).TrimEnd('\\');
            var ini = Path.Combine(folder, "desktop.ini");
            var key = Saved.Keys.FirstOrDefault(k => string.Equals(k, folder, StringComparison.OrdinalIgnoreCase)) ?? folder;
            if (!Saved.TryGetValue(key, out var backup))
            {
                Saved[key] = backup = new FolderBackup
                {
                    Ini = File.Exists(ini) ? Convert.ToBase64String(File.ReadAllBytes(ini)) : null,
                    IniAttributes = File.Exists(ini) ? (int)File.GetAttributes(ini) : 0,
                    WasReadOnly = (File.GetAttributes(folder) & FileAttributes.ReadOnly) != 0,
                };
            }
            backup.Color = color;
            Settings.Save(); // eerst bewaren, dan pas veranderen

            var icon = IconFile(color);
            if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
            else File.WriteAllText(ini, "[.ShellClassInfo]\r\n", Encoding.Unicode);
            const string part = ".ShellClassInfo";
            if (!Native.WritePrivateProfileString(part, "IconResource", icon + ",0", ini)) throw new System.ComponentModel.Win32Exception();
            Native.WritePrivateProfileString(part, "IconFile", null, ini);
            Native.WritePrivateProfileString(part, "IconIndex", null, ini);
            Native.WritePrivateProfileString(null, null, null, ini); // meteen wegschrijven
            File.SetAttributes(ini, HiddenSystem);
            File.SetAttributes(folder, File.GetAttributes(folder) | FileAttributes.ReadOnly); // zo weet Verkenner dat hij desktop.ini moet lezen
            Tell(folder);
        }

        public static void Restore(string folder)
        {
            if (!Saved.TryGetValue(folder, out var backup)) return;
            if (Directory.Exists(folder))
            {
                var ini = Path.Combine(folder, "desktop.ini");
                if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
                if (backup.Ini == null) File.Delete(ini);
                else { File.WriteAllBytes(ini, Convert.FromBase64String(backup.Ini)); File.SetAttributes(ini, (FileAttributes)backup.IniAttributes); }
                if (!backup.WasReadOnly) File.SetAttributes(folder, File.GetAttributes(folder) & ~FileAttributes.ReadOnly);
                Tell(folder);
            }
            Saved.Remove(folder);
            Settings.Save();
        }

        /// <summary>Zet alle mappen terug. Geeft de mappen die niet lukten.</summary>
        public static List<string> RestoreAll()
        {
            var failed = new List<string>();
            foreach (var folder in Saved.Keys.ToList())
                try { Restore(folder); } catch (Exception x) { App.Log(x); failed.Add(folder); }
            return failed;
        }

        static void Tell(string folder)
        {
            const int UpdateItem = 0x2000, UpdateFolder = 0x1000; const uint PathNow = 0x1005;
            Native.SHChangeNotify(UpdateItem, PathNow, folder, null);
            var parent = Path.GetDirectoryName(folder);
            if (parent != null) Native.SHChangeNotify(UpdateFolder, PathNow, parent, null);
        }

        // ---------- pictogram ----------

        static Color Shade(uint c, double part, byte other)
        {
            byte Mix(uint v) => (byte)Math.Round((v & 0xFF) * (1 - part) + other * part);
            return Color.FromRgb(Mix(c >> 16), Mix(c >> 8), Mix(c));
        }

        /// <summary>Tekent een map in een vak van 100 bij 100.</summary>
        public static Drawing Picture(uint color)
        {
            var group = new DrawingGroup();
            using (var dc = group.Open())
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 100, 100));
                dc.DrawGeometry(new SolidColorBrush(Shade(color, 0.28, 0)), null, Geometry.Parse("M4,24 Q4,16 12,16 L36,16 Q40,16 43,19 L50,26 L88,26 Q96,26 96,34 L96,60 L4,60 Z"));
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0xFB, 0xF8, 0xF2)), null, new Rect(12, 31, 76, 30), 3, 3);
                dc.DrawRoundedRectangle(new LinearGradientBrush(Shade(color, 0.22, 255), Shade(color, 0.04, 0), 90), null, new Rect(4, 38, 92, 48), 8, 8);
            }
            group.Freeze();
            return group;
        }

        static string IconFile(uint color)
        {
            var folder = Path.Combine(Settings.Folder, "mappen");
            var path = Path.Combine(folder, "map-" + (color & 0xFFFFFF).ToString("x6") + ".ico");
            if (File.Exists(path)) return path;
            Directory.CreateDirectory(folder);
            var pictures = new List<byte[]>();
            foreach (int size in Sizes)
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen()) dc.DrawImage(new DrawingImage(Picture(color)), new Rect(0, 0, size, size));
                var image = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                image.Render(visual);
                var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
                using (var memory = new MemoryStream()) { png.Save(memory); pictures.Add(memory.ToArray()); }
            }
            using (var file = new BinaryWriter(File.Create(path)))
            {
                file.Write((short)0); file.Write((short)1); file.Write((short)Sizes.Length);
                int at = 6 + 16 * Sizes.Length;
                for (int i = 0; i < Sizes.Length; i++)
                {
                    byte side = (byte)(Sizes[i] % 256); // 256 schrijf je als 0
                    file.Write(side); file.Write(side); file.Write((short)0); file.Write((short)1); file.Write((short)32);
                    file.Write(pictures[i].Length); file.Write(at);
                    at += pictures[i].Length;
                }
                foreach (var picture in pictures) file.Write(picture);
            }
            return path;
        }
    }
}
