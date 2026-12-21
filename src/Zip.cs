using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Reflection;

static class Zip
{
    // フォルダの中身をまとめて圧縮する(よけたファイルのフォルダは入れない)
    public static int Pack(string folder, string zipPath)
    {
        int n = 0;
        var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
        using (var z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            foreach (var f in files)
            {
                var rel = f.Substring(root.Length).Replace('\\', '/');
                if (rel.StartsWith("_backup_") || Path.GetFullPath(f) == Path.GetFullPath(zipPath)) continue;
                z.CreateEntryFromFile(f, rel);
                n++;
            }
        return n;
    }

    // 解凍する。上書きされるファイルは消さずに _backup_日時 へ移す
    public static int Unpack(string zipPath, string folder, bool moveOldJars)
    {
        var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var backup = Path.Combine(root, "_backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        int n = 0;
        using (var z = ZipFile.OpenRead(zipPath))
        {
            // 先に全部の行き先を確認する(フォルダの外に出るものがあれば中止)
            foreach (var e in z.Entries)
                if (!Path.GetFullPath(Path.Combine(root, e.FullName)).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("フォルダの外に書き込もうとする危険なzipです");
            if (moveOldJars)
                foreach (var f in Directory.GetFiles(root, "*.jar")) Move(f, root, backup);
            foreach (var e in z.Entries)
            {
                var dest = Path.GetFullPath(Path.Combine(root, e.FullName));
                if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(dest); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                if (File.Exists(dest)) Move(dest, root, backup);
                e.ExtractToFile(dest);
                n++;
            }
        }
        return n;
    }

    static void Move(string file, string root, string backup)
    {
        var to = Path.Combine(backup, file.Substring(root.Length));
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        File.Move(file, to);
    }

    [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);

    static object Get(object o, string name, params object[] args)
    {
        return o.GetType().InvokeMember(name, BindingFlags.InvokeMethod | BindingFlags.GetProperty, null, o, args);
    }

    // 開いているエクスプローラーのフォルダ(手前にある順)
    public static List<string> OpenFolders()
    {
        var found = new List<KeyValuePair<long, string>>();
        var shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        var windows = Get(shell, "Windows");
        int count = Convert.ToInt32(Get(windows, "Count"));
        for (int i = 0; i < count; i++)
        {
            try
            {
                var w = Get(windows, "Item", i);
                if (w == null) continue;
                var path = (string)Get(Get(Get(Get(w, "Document"), "Folder"), "Self"), "Path");
                if (Directory.Exists(path)) found.Add(new KeyValuePair<long, string>(Convert.ToInt64(Get(w, "HWND")), path));
            }
            catch { }
        }
        var order = new List<long>();
        for (var h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero; h = GetWindow(h, 2)) order.Add(h.ToInt64());
        found.Sort((a, b) => order.IndexOf(a.Key).CompareTo(order.IndexOf(b.Key)));
        var result = new List<string>();
        foreach (var f in found) if (!result.Contains(f.Value)) result.Add(f.Value);
        return result;
    }
}
