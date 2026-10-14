using System;
using System.IO;
using System.Text;
using ArrowCanvas.Core;
using ArrowCanvas.Persistence;
using UnityEngine;

namespace ArrowCanvas.Services
{
    public enum SaveLoadSource
    {
        NewProfile,
        Primary,
        Backup,
        RecoveredFromCorruption
    }

    /// <summary>
    /// File storage with crash-safe writes: data is written to a temp file, flushed to disk, then swapped in with
    /// File.Replace which keeps the previous good file as ".bak". Loading falls back to the backup if the primary is
    /// missing or corrupt; unreadable files are preserved as ".corrupt" copies instead of being deleted.
    /// </summary>
    public sealed class FileSaveStore
    {
        public readonly string Directory;
        public readonly string FileName;
        public string PrimaryPath => Path.Combine(Directory, FileName);
        public string BackupPath => PrimaryPath + ".bak";
        public string TempPath => PrimaryPath + ".tmp";

        public FileSaveStore(string directory, string fileName = "arrowcanvas_save.json")
        {
            Directory = directory;
            FileName = fileName;
        }

        public void WriteAtomic(string contents)
        {
            System.IO.Directory.CreateDirectory(Directory);
            var bytes = Encoding.UTF8.GetBytes(contents);
            using (var fs = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(PrimaryPath))
            {
                try
                {
                    File.Replace(TempPath, PrimaryPath, BackupPath, true);
                    return;
                }
                catch (Exception e) when (e is PlatformNotSupportedException || e is IOException)
                {
                    // Some file systems lack an atomic replace; fall back to copy-to-backup then move.
                    File.Copy(PrimaryPath, BackupPath, true);
                    File.Delete(PrimaryPath);
                }
            }
            File.Move(TempPath, PrimaryPath);
        }

        public string TryRead(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null; }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Could not read {path}: {e.Message}");
                return null;
            }
        }

        public void Quarantine(string path, long unix)
        {
            try { if (File.Exists(path)) File.Copy(path, $"{path}.corrupt-{unix}", true); }
            catch (Exception e) { Debug.LogWarning($"[Save] Could not quarantine {path}: {e.Message}"); }
        }

        public void DeleteAll()
        {
            foreach (var p in new[] { PrimaryPath, BackupPath, TempPath })
                if (File.Exists(p)) File.Delete(p);
        }
    }

    public sealed class SaveManager
    {
        private readonly FileSaveStore _store;
        private readonly IClock _clock;

        public SaveData Data { get; private set; }
        public SaveLoadSource LoadSource { get; private set; }
        public bool IsDirty { get; private set; }
        /// <summary>True when the file on disk came from a newer build: we must never overwrite it.</summary>
        public bool WritesSuspended { get; private set; }
        public event Action<SaveData> DataReplaced;

        public SaveManager(FileSaveStore store, IClock clock)
        {
            _store = store;
            _clock = clock;
        }

        public static SaveManager CreateDefault(IClock clock) =>
            new SaveManager(new FileSaveStore(Application.persistentDataPath), clock);

        public SaveData Load()
        {
            long now = _clock.UnixNow;
            var primary = _store.TryRead(_store.PrimaryPath);
            if (TryParse(primary, out var data))
            {
                LoadSource = SaveLoadSource.Primary;
            }
            else
            {
                if (primary != null) _store.Quarantine(_store.PrimaryPath, now);
                var backup = _store.TryRead(_store.BackupPath);
                if (TryParse(backup, out data))
                {
                    LoadSource = SaveLoadSource.Backup;
                    Debug.LogWarning("[Save] Primary save unreadable; restored from backup.");
                }
                else
                {
                    if (backup != null) _store.Quarantine(_store.BackupPath, now);
                    data = SaveData.CreateNew(now);
                    LoadSource = primary != null || backup != null ? SaveLoadSource.RecoveredFromCorruption : SaveLoadSource.NewProfile;
                }
            }

            try { data = SaveMigrator.Migrate(data, now); }
            catch (InvalidOperationException e)
            {
                // A save from a newer build: keep the file untouched and run on a fresh in-memory profile.
                Debug.LogError("[Save] " + e.Message);
                data = SaveData.CreateNew(now);
                LoadSource = SaveLoadSource.RecoveredFromCorruption;
                WritesSuspended = true;
            }
            Data = data;
            if (LoadSource != SaveLoadSource.Primary && !WritesSuspended) Save();
            return Data;
        }

        public static bool TryParse(string json, out SaveData data)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                data = JsonUtility.FromJson<SaveData>(json);
                return data != null && data.schemaVersion > 0;
            }
            catch (Exception)
            {
                data = null;
                return false;
            }
        }

        public void MarkDirty() => IsDirty = true;

        public void Save()
        {
            if (Data == null || WritesSuspended) return;
            Data.lastSavedUnix = _clock.UnixNow;
            Data.saveCounter++;
            try
            {
                _store.WriteAtomic(JsonUtility.ToJson(Data));
                IsDirty = false;
            }
            catch (Exception e)
            {
                IsDirty = true;
                Debug.LogError($"[Save] Write failed: {e.Message}");
            }
        }

        public void SaveIfDirty()
        {
            if (IsDirty) Save();
        }

        public string ExportJson() => JsonUtility.ToJson(Data, true);

        /// <summary>Validates and replaces all progress with an exported backup. Returns false if invalid.</summary>
        public bool ImportJson(string json, out string error)
        {
            error = null;
            if (!TryParse(json, out var imported))
            {
                error = "invalid";
                return false;
            }
            try { imported = SaveMigrator.Migrate(imported, _clock.UnixNow); }
            catch (InvalidOperationException)
            {
                error = "newer";
                return false;
            }
            Data = imported;
            WritesSuspended = false; // an explicit import is the player's choice to replace local data
            Save();
            DataReplaced?.Invoke(Data);
            return true;
        }

        public void ResetProgress()
        {
            var settings = Data?.settings;
            Data = SaveData.CreateNew(_clock.UnixNow);
            if (settings != null) Data.settings = settings; // keep accessibility/audio preferences
            Data.profile.consentFlowCompleted = true;
            Save();
            DataReplaced?.Invoke(Data);
        }
    }
}
