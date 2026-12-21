using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

// GitHub の一覧(manifest.txt)と中身が違うファイルを更新する
static class Updater
{
    public static string Base = "https://raw.githubusercontent.com/sharkfin13/my-launcher/main/";
    public class Entry { public string Name, Hash, LocalPath; }

    static byte[] Fetch(string name)
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
        using (var w = new WebClient()) return w.DownloadData(Base + Uri.EscapeDataString(name));
    }

    public static string Hash(byte[] data)
    {
        using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    // 更新が必要なファイルを調べる
    public static List<Entry> Check(string exePath, string gameDir)
    {
        var result = new List<Entry>();
        foreach (var line in Encoding.UTF8.GetString(Fetch("manifest.txt")).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var a = line.Trim('\uFEFF').Split('\t');
            // 名前にフォルダの指定が入っているものは無視する
            if (a.Length != 2 || a[0] != Path.GetFileName(a[0])) continue;
            var local = a[0] == "MyLauncher.exe" ? exePath : Path.Combine(gameDir, a[0]);
            if (File.Exists(local) && Hash(File.ReadAllBytes(local)) == a[1]) continue;
            result.Add(new Entry { Name = a[0], Hash = a[1], LocalPath = local });
        }
        return result;
    }

    // ダウンロードして中身を確かめてから入れ替える
    public static void Apply(Entry e)
    {
        var data = Fetch(e.Name);
        if (Hash(data) != e.Hash) throw new Exception(e.Name + " の中身が一覧と合いません。少し待ってからもう一度試してください");
        Directory.CreateDirectory(Path.GetDirectoryName(e.LocalPath));
        var temp = e.LocalPath + ".new";
        File.WriteAllBytes(temp, data);
        var old = e.LocalPath + ".old";
        if (File.Exists(old)) File.Delete(old);
        // 動いている exe は上書きできないが、名前は変えられる
        if (File.Exists(e.LocalPath)) File.Move(e.LocalPath, old);
        try { File.Move(temp, e.LocalPath); }
        catch { if (File.Exists(old)) File.Move(old, e.LocalPath); throw; }
    }
}
