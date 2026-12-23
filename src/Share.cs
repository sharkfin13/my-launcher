using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

// Radmin VPN の中だけで zip を渡し合う
static class Share
{
    public const int Port = 47821;
    const long MaxSize = 4L * 1024 * 1024 * 1024;
    public static readonly List<string> Files = new List<string>(); // 公開すると選んだ zip だけ
    static TcpListener tcp; static UdpClient udp;
    public static bool Running { get { return tcp != null; } }

    // Radmin VPN のアドレスは 26.x.x.x
    public static Func<IPAddress, bool> Allowed = a => a.AddressFamily == AddressFamily.InterNetwork && a.GetAddressBytes()[0] == 26;

    public static IPAddress MyAddress()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && (n.Name + n.Description).IndexOf("Radmin", StringComparison.OrdinalIgnoreCase) >= 0)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses.Select(u => u.Address))
            .FirstOrDefault(Allowed);
    }

    public static void Start(IPAddress ip)
    {
        Stop();
        var t = new TcpListener(ip, Port); t.Start(); tcp = t;
        new Thread(() => {
            while (true)
            {
                TcpClient c;
                try { c = t.AcceptTcpClient(); } catch { return; }
                ThreadPool.QueueUserWorkItem(_ => Serve(c));
            }
        }) { IsBackground = true }.Start();
        try
        {
            // 「誰かいますか」に返事をする
            var u = new UdpClient();
            u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            u.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
            udp = u;
            new Thread(() => {
                while (true)
                {
                    try
                    {
                        var from = new IPEndPoint(IPAddress.Any, 0);
                        var msg = Encoding.UTF8.GetString(u.Receive(ref from));
                        if (msg != "MYLAUNCHER?" || !Allowed(from.Address) || from.Address.Equals(ip)) continue;
                        var reply = Encoding.UTF8.GetBytes("MYLAUNCHER! " + Environment.MachineName);
                        u.Send(reply, reply.Length, from);
                    }
                    catch { if (udp != u) return; }
                }
            }) { IsBackground = true }.Start();
        }
        catch { udp = null; } // 自動で探せなくても、アドレス入力では使える
    }

    // ---- 自動公開 ----
    static IPAddress current;

    public static bool Auto(string dir) { return !File.Exists(Path.Combine(dir, "noauto.txt")); }

    public static void SetAuto(string dir, bool on)
    {
        var f = Path.Combine(dir, "noauto.txt");
        if (on) File.Delete(f); else File.WriteAllText(f, "off");
    }

    public static void Load(string dir)
    {
        var f = Path.Combine(dir, "shared.txt");
        lock (Files)
            if (Files.Count == 0 && File.Exists(f)) Files.AddRange(File.ReadAllLines(f, Encoding.UTF8).Where(File.Exists));
    }

    // Radmin VPN につながっていて公開する zip があれば公開し、そうでなければ止める。公開中の数を返す
    public static int Sync(string dir)
    {
        int n; lock (Files) n = Files.Count(File.Exists);
        var me = Auto(dir) && n > 0 ? MyAddress() : null;
        if (me == null) { Stop(); return 0; }
        if (!Running || !me.Equals(current)) { Start(me); current = me; }
        return n;
    }

    public static void Stop()
    {
        if (tcp != null) { tcp.Stop(); tcp = null; }
        if (udp != null) { var u = udp; udp = null; u.Close(); }
    }

    static string ReadLine(Stream s)
    {
        var b = new List<byte>(); int x;
        while ((x = s.ReadByte()) >= 0 && x != '\n' && b.Count < 1000) b.Add((byte)x);
        return Encoding.UTF8.GetString(b.ToArray());
    }
    static void WriteLine(Stream s, string t) { var b = Encoding.UTF8.GetBytes(t + "\n"); s.Write(b, 0, b.Length); }

    static void Serve(TcpClient c)
    {
        try
        {
            using (c)
            {
                if (!Allowed(((IPEndPoint)c.Client.RemoteEndPoint).Address)) return;
                c.ReceiveTimeout = 30000; c.SendTimeout = 120000;
                var s = c.GetStream();
                var cmd = ReadLine(s);
                string[] files; lock (Files) files = Files.Where(File.Exists).ToArray();
                if (cmd == "LIST")
                {
                    foreach (var f in files) WriteLine(s, Path.GetFileName(f) + "\t" + new FileInfo(f).Length);
                }
                else if (cmd.StartsWith("GET "))
                {
                    // 公開一覧にある名前だけを返す
                    var f = files.FirstOrDefault(x => Path.GetFileName(x) == cmd.Substring(4));
                    if (f == null) return;
                    using (var fs = File.OpenRead(f)) { WriteLine(s, fs.Length.ToString()); fs.CopyTo(s); }
                }
            }
        }
        catch { }
    }

    static TcpClient Connect(IPAddress ip)
    {
        if (!Allowed(ip)) throw new Exception("Radmin VPN のアドレス(26.で始まる)を入れてください");
        var c = new TcpClient();
        if (!c.ConnectAsync(ip, Port).Wait(4000)) { c.Close(); throw new Exception("相手につながりません(相手が公開中か確認してください)"); }
        c.ReceiveTimeout = c.SendTimeout = 60000;
        return c;
    }

    public static List<string[]> List(IPAddress ip)
    {
        var result = new List<string[]>();
        using (var c = Connect(ip))
        {
            var s = c.GetStream(); WriteLine(s, "LIST");
            string line;
            while (result.Count < 200 && (line = ReadLine(s)).Length > 0) result.Add(line.Split('\t'));
        }
        return result;
    }

    // 途中で切れたら3回までやり直す。progress には 0〜100 が来る
    public static void Download(IPAddress ip, string name, string dest, Action<int> progress)
    {
        string why = "";
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            long got = 0, size = -1;
            try
            {
                using (var c = Connect(ip))
                {
                    var s = c.GetStream(); WriteLine(s, "GET " + name);
                    if (!long.TryParse(ReadLine(s), out size) || size < 0 || size > MaxSize) throw new Exception("相手がこのzipを渡せませんでした");
                    var buf = new byte[65536]; int shown = -1;
                    using (var fs = File.Create(dest))
                        while (got < size)
                        {
                            int n = s.Read(buf, 0, (int)Math.Min(buf.Length, size - got));
                            if (n <= 0) throw new Exception("相手が途中で切りました");
                            fs.Write(buf, 0, n); got += n;
                            int p = (int)(got * 100 / size);
                            if (p != shown && progress != null) { shown = p; progress(p); }
                        }
                }
                return;
            }
            catch (Exception ex)
            {
                why = Reason(ex) + (size > 0 ? "(" + (got / 1048576) + " / " + (size / 1048576) + " MBまで)" : "(受け取りが始まる前)");
                if (attempt < 3) Thread.Sleep(2000);
            }
        }
        throw new Exception("3回やり直しましたが受け取れませんでした。" + why);
    }

    // 「転送接続からデータを読み取れません」の中にある本当の理由を取り出す
    public static string Reason(Exception ex)
    {
        while (ex.InnerException != null) ex = ex.InnerException;
        var se = ex as SocketException;
        if (se == null) return ex.Message;
        if (se.SocketErrorCode == SocketError.TimedOut) return "相手から返事がありません";
        if (se.SocketErrorCode == SocketError.ConnectionReset) return "相手側で接続が切られました";
        return se.Message;
    }

    public static List<IPAddress> Find(IPAddress me)
    {
        var found = new List<IPAddress>();
        using (var u = new UdpClient(new IPEndPoint(me, 0)))
        {
            u.EnableBroadcast = true; u.Client.ReceiveTimeout = 500;
            var q = Encoding.UTF8.GetBytes("MYLAUNCHER?");
            u.Send(q, q.Length, new IPEndPoint(IPAddress.Parse("26.255.255.255"), Port));
            var until = DateTime.Now.AddSeconds(2);
            while (DateTime.Now < until)
            {
                try
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    if (Encoding.UTF8.GetString(u.Receive(ref from)).StartsWith("MYLAUNCHER!") && Allowed(from.Address) && !found.Contains(from.Address)) found.Add(from.Address);
                }
                catch (SocketException) { }
            }
        }
        return found;
    }
}
