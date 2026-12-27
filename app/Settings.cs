using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace Bureaustijl
{
    public enum BarMode { Normal, Color, Acrylic, Gradient, Stripes, Rainbow, Vertical, Center }
    public enum BarAlign { Unchanged, Left, Center, Right }
    // Nieuwe waarden achteraan: de instellingen bewaren het nummer.
    public enum Decor { None, Christmas, Winter, Halloween, NewYear, Blossom, Leaves, Hearts, Bubbles, Rain, Party, Twinkle, Neon }
    public enum Pet { None, Cat, Dog, Duck, Penguin, Ghost }
    public enum Corners { Standard, Square, Round, Small } // de nummers van Windows zelf
    public enum LiveKind { None, Scene, Video }

    [DataContract]
    public class BarSettings
    {
        [DataMember] public BarMode Mode;
        [DataMember] public uint Color = 0xFF1F6F54;
        [DataMember] public uint Color2 = 0xFFB3202A;
        [DataMember] public int Opacity = 0;          // procent
        [DataMember] public bool HideLine = true;
        [DataMember] public BarAlign Align = BarAlign.Unchanged;
        [DataMember] public Decor Decor;
        [DataMember] public Pet Pet;
        public BarSettings Clone() => (BarSettings)MemberwiseClone();
    }

    [DataContract]
    public class LiveSettings
    {
        [DataMember] public LiveKind Kind;
        [DataMember] public string Source; // naam van de scene of pad van de video
        public LiveSettings Clone() => (LiveSettings)MemberwiseClone();
    }

    [DataContract]
    public class Look
    {
        [DataMember] public BarSettings Bar = new BarSettings();
        [DataMember] public Dictionary<string, LiveSettings> Live = new Dictionary<string, LiveSettings>();
        public Look Clone()
        {
            var copy = new Look { Bar = Bar.Clone() };
            foreach (var p in Live) copy.Live[p.Key] = p.Value.Clone();
            return copy;
        }
    }

    [DataContract]
    public class ExplorerSettings
    {
        [DataMember] public bool Tint;             // rand en titelbalk kleuren
        [DataMember] public bool FollowBar = true; // dezelfde kleur als de taakbalk
        [DataMember] public uint Color = 0xFF1D4ED8;
        [DataMember] public Corners Corners;
        [DataMember] public bool ShortTint;        // alleen het bovenste stuk kleuren
    }

    /// <summary>Hoe een map eruitzag voordat hij een kleur kreeg.</summary>
    [DataContract]
    public class FolderBackup
    {
        [DataMember] public uint Color;
        [DataMember] public string Ini;            // oude desktop.ini (base64), null = was er niet
        [DataMember] public int IniAttributes;
        [DataMember] public bool WasReadOnly;
    }

    [DataContract]
    public class Original
    {
        [DataMember] public Dictionary<string, int> Registry = new Dictionary<string, int>(); // -1 = bestond niet
        [DataMember] public Dictionary<string, string> Wallpapers = new Dictionary<string, string>();
        [DataMember] public int WallpaperPosition = -1;
        [DataMember] public int AutoHide = -1;
    }

    [DataContract]
    public class Settings
    {
        [DataMember] public Look Look = new Look();
        [DataMember] public Look BeforeTheme;
        [DataMember] public string Theme;
        [DataMember] public bool PauseWhenCovered = true;
        [DataMember] public int Fps = 24;
        [DataMember] public bool ModuleBlocked;
        [DataMember] public bool PlainStart;   // startmenu niet meekleuren
        [DataMember] public bool StartBlocked; // uitgezet omdat het startmenu ermee stopte
        [DataMember] public ExplorerSettings Explorer = new ExplorerSettings();
        [DataMember] public Dictionary<string, FolderBackup> Folders = new Dictionary<string, FolderBackup>();
        [DataMember] public Original Original = new Original();

        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bureaustijl");
        static readonly string FilePath = Path.Combine(Folder, "instellingen.json");
        static readonly DataContractJsonSerializer Serializer = new DataContractJsonSerializer(typeof(Settings));

        public static Settings Current { get; private set; } = new Settings();

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                using (var stream = File.OpenRead(FilePath)) Current = (Settings)Serializer.ReadObject(stream);
            }
            catch (Exception)
            {
                // Beschadigd bestand: bewaar het ernaast en begin opnieuw.
                try { File.Copy(FilePath, FilePath + ".kapot", true); } catch (IOException) { }
                Current = new Settings();
            }
            var s = Current;
            s.Look = s.Look ?? new Look();
            s.Look.Bar = s.Look.Bar ?? new BarSettings();
            s.Look.Live = s.Look.Live ?? new Dictionary<string, LiveSettings>();
            s.Explorer = s.Explorer ?? new ExplorerSettings();
            s.Folders = s.Folders ?? new Dictionary<string, FolderBackup>();
            s.Original = s.Original ?? new Original();
            if (s.Fps < 5) s.Fps = 24; // instellingen van versie 0.1.0
        }

        public static void Save()
        {
            Directory.CreateDirectory(Folder);
            var temp = FilePath + ".nieuw";
            using (var stream = File.Create(temp)) Serializer.WriteObject(stream, Current);
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null); else File.Move(temp, FilePath);
        }

        public LiveSettings LiveFor(string key) => Look.Live.TryGetValue(key, out var live) ? live : new LiveSettings();
    }
}
