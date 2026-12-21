using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using System.Windows.Input;

namespace FlashRecorder
{
    public sealed class RecentItem
    {
        public string Path;
        public string Kind;
        public string CreatedAt;
        public double DurationSeconds;
        public long Bytes;
        public int Width;
        public int Height;
    }

    /// <summary>User-editable preferences, serialized as plain XML next to the user profile.</summary>
    [XmlRoot("FlashRecorderSettings")]
    public sealed class AppSettings
    {
        public const int SettingsSchemaVersion = 1;
        public int SchemaVersion = SettingsSchemaVersion;
        public string RecordHotkey = AppPaths.RecordHotkeyDefault;
        public string ScreenshotHotkey = AppPaths.ScreenshotHotkeyDefault;
        public string SaveDirectory = AppPaths.DefaultSaveDirectory;
        public bool SoundEnabled = true;
        public int Volume = 70;
        public bool AutoExtract = true;
        public int FrameRate = 30;
        public List<RecentItem> RecentFiles = new List<RecentItem>();

        [XmlIgnore]
        public HotkeyChord RecordChord
        {
            get { return HotkeyChord.ParseOrDefault(RecordHotkey, new HotkeyChord(HotModifiers.Control | HotModifiers.Alt, Key.R)); }
        }

        [XmlIgnore]
        public HotkeyChord ScreenshotChord
        {
            get { return HotkeyChord.ParseOrDefault(ScreenshotHotkey, new HotkeyChord(HotModifiers.Control | HotModifiers.Alt, Key.S)); }
        }

        public static AppSettings CreateDefault()
        {
            AppSettings s = new AppSettings();
            s.Normalize();
            return s;
        }

        public static AppSettings Load()
        {
            try
            {
                if (!File.Exists(AppPaths.SettingsFile)) return CreateDefault();
                XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                AppSettings loaded;
                using (FileStream fs = new FileStream(AppPaths.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    loaded = (AppSettings)serializer.Deserialize(fs);
                }
                if (loaded == null) return CreateDefault();
                loaded.Normalize();
                return loaded;
            }
            catch (Exception ex)
            {
                AppLog.Error("读取设置失败，使用默认值", ex);
                return CreateDefault();
            }
        }

        public void Normalize()
        {
            HotkeyChord fallbackRecord = new HotkeyChord(HotModifiers.Control | HotModifiers.Alt, Key.R);
            HotkeyChord fallbackShot = new HotkeyChord(HotModifiers.Control | HotModifiers.Alt, Key.S);
            HotkeyChord rec = HotkeyChord.ParseOrDefault(RecordHotkey, fallbackRecord);
            HotkeyChord shot = HotkeyChord.ParseOrDefault(ScreenshotHotkey, fallbackShot);
            if (rec.SameAs(shot))
            {
                if (!rec.SameAs(fallbackShot)) shot = fallbackShot;
                else rec = fallbackRecord;
            }
            RecordHotkey = rec.ToStorageString();
            ScreenshotHotkey = shot.ToStorageString();
            SaveDirectory = (SaveDirectory ?? string.Empty).Trim().Trim('"');
            if (SaveDirectory.Length == 0) SaveDirectory = AppPaths.DefaultSaveDirectory;
            if (Volume < 0) Volume = 0;
            if (Volume > 100) Volume = 100;
            if (FrameRate != 30 && FrameRate != 60) FrameRate = 30;
            if (RecentFiles == null) RecentFiles = new List<RecentItem>();
            if (SchemaVersion <= 0) SchemaVersion = SettingsSchemaVersion;
        }

        public bool TrySave(out string error)
        {
            error = null;
            Normalize();
            string temp = AppPaths.SettingsFile + ".tmp";
            try
            {
                Directory.CreateDirectory(AppPaths.RoamingDir);
                XmlWriterSettings ws = new XmlWriterSettings();
                ws.Indent = true;
                ws.Encoding = new UTF8Encoding(false);
                XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                using (XmlWriter writer = XmlWriter.Create(temp, ws))
                {
                    serializer.Serialize(writer, this);
                }
                if (File.Exists(AppPaths.SettingsFile))
                {
                    File.Replace(temp, AppPaths.SettingsFile, null);
                }
                else
                {
                    File.Move(temp, AppPaths.SettingsFile);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                AppLog.Error("保存设置失败", ex);
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                return false;
            }
        }

        public void AddRecent(string path, string kind, double durationSeconds, long bytes, int width, int height)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (RecentFiles == null) RecentFiles = new List<RecentItem>();
            RecentFiles.RemoveAll(delegate(RecentItem r) { return r != null && string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase); });
            RecentFiles.Insert(0, new RecentItem { Path = path, Kind = kind, CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), DurationSeconds = durationSeconds, Bytes = bytes, Width = width, Height = height });
            if (RecentFiles.Count > 6) RecentFiles.RemoveRange(6, RecentFiles.Count - 6);
        }
    }
}
