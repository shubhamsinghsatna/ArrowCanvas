using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// Minimal synchronous .unitypackage extractor (gzip + ustar). Each entry folder holds "pathname", "asset" and
    /// "asset.meta"; the meta keeps the original GUID so references inside the package stay intact.
    /// </summary>
    public static class UnityPackageExtractor
    {
        public static int Extract(string packagePath, string projectRoot)
        {
            var entries = new Dictionary<string, Dictionary<string, byte[]>>();
            using (var fs = File.OpenRead(packagePath))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            {
                var header = new byte[512];
                while (ReadFully(gz, header, 512))
                {
                    if (header[0] == 0) break;
                    string name = Encoding.ASCII.GetString(header, 0, 100).TrimEnd('\0');
                    string prefix = Encoding.ASCII.GetString(header, 345, 155).TrimEnd('\0');
                    if (!string.IsNullOrEmpty(prefix)) name = prefix + "/" + name;
                    long size = Convert.ToInt64(Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' '), 8);
                    var data = new byte[size];
                    if (size > 0 && !ReadFully(gz, data, (int)size)) break;
                    int pad = (int)((512 - size % 512) % 512);
                    if (pad > 0) ReadFully(gz, new byte[pad], pad);
                    char type = (char)header[156];
                    if (type != '0' && type != '\0') continue;
                    name = name.TrimStart('.', '/');
                    int slash = name.IndexOf('/');
                    if (slash < 0) continue;
                    string guid = name.Substring(0, slash), file = name.Substring(slash + 1);
                    if (!entries.TryGetValue(guid, out var e)) entries[guid] = e = new Dictionary<string, byte[]>();
                    e[file] = data;
                }
            }
            int written = 0;
            foreach (var e in entries.Values)
            {
                if (!e.TryGetValue("pathname", out var pathBytes)) continue;
                string rel = Encoding.UTF8.GetString(pathBytes).Split('\n')[0].Trim();
                string full = Path.Combine(projectRoot, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                if (e.TryGetValue("asset", out var asset)) { File.WriteAllBytes(full, asset); written++; }
                else Directory.CreateDirectory(full);
                if (e.TryGetValue("asset.meta", out var meta)) File.WriteAllBytes(full + ".meta", meta);
            }
            return written;
        }

        private static bool ReadFully(Stream s, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = s.Read(buffer, read, count - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }
    }
}
