using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows.Forms;

// 「フォルダ道具」のページに最初から出ている、Radmin VPN の公開と受け取り
class SharePanel : Panel
{
    readonly ListBox mine = new ListBox(), theirs = new ListBox();
    readonly ComboBox peer = new ComboBox();
    readonly CheckBox publish = new CheckBox();
    readonly Label address = new Label(), msg = new Label();
    readonly string dataDir, saveFile, peerFile;
    readonly Func<string> folder;
    bool busy;

    public SharePanel(string dir, Func<string> targetFolder)
    {
        dataDir = dir; folder = targetFolder;
        saveFile = Path.Combine(dir, "shared.txt"); peerFile = Path.Combine(dir, "peer.txt");
        Size = new Size(640, 400);

        Add(Title("公開するzip"), 0, 0, 300);
        publish.Text = "接続中は自動で公開";
        publish.Checked = Share.Auto(dir);
        publish.CheckedChanged += (s, e) => Run(() => { Share.SetAuto(dataDir, publish.Checked); Share.Sync(dataDir); });
        Add(publish, 0, 30, 300);
        List_(mine, 0, 62, 300, 212);
        Add(Btn("zipを追加", () => {
            using (var d = new OpenFileDialog { Filter = "zip|*.zip", Multiselect = true })
            {
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                lock (Share.Files)
                    foreach (var f in d.FileNames)
                        if (!Share.Files.Any(x => Path.GetFileName(x) == Path.GetFileName(f))) Share.Files.Add(f);
                Keep(); Refill(); Share.Sync(dataDir);
            }
        }), 0, 282, 146);
        Add(Btn("公開から外す", () => {
            if (mine.SelectedIndex < 0) return;
            lock (Share.Files) Share.Files.RemoveAt(mine.SelectedIndex);
            Keep(); Refill(); Share.Sync(dataDir);
        }), 154, 282, 146);
        address.ForeColor = Theme.Dim;
        Add(address, 0, 322, 300);

        Add(Title("友達から受け取る"), 320, 0, 300);
        Add(peer, 320, 30, 196);
        if (File.Exists(peerFile)) peer.Text = File.ReadAllText(peerFile).Trim();
        Add(Btn("探す", Search), 524, 28, 96);
        List_(theirs, 320, 62, 300, 212);
        Add(Btn("ダウンロードして解凍", Get), 320, 282, 300);
        msg.ForeColor = Theme.Gold;
        Add(msg, 320, 322, 300);
        msg.Height = 76;
        Reload_();
    }

    // ページを開くたびに呼ぶ。友達も自動で探す
    public void Reload_()
    {
        var me = Share.MyAddress();
        address.Text = me == null ? "Radmin VPNに接続すると使えます" : "自分のアドレス: " + me;
        Refill();
        if (me != null) Search();
    }

    // 作った zip を公開一覧に入れる(同じ名前の古いものは置き換える)
    public void Publish(string zip)
    {
        lock (Share.Files)
        {
            Share.Files.RemoveAll(x => Path.GetFileName(x) == Path.GetFileName(zip));
            Share.Files.Add(zip);
        }
        Keep(); Refill();
        publish.Checked = true;
        Share.Sync(dataDir);
    }

    void Search()
    {
        if (busy) return;
        var me = Share.MyAddress();
        if (me == null) throw new Exception("Radmin VPNに接続してください");
        var typed = peer.Text.Trim();
        busy = true; msg.Text = "友達を探しています…";
        var work = new BackgroundWorker();
        work.DoWork += (s, e) => {
            var found = Share.Find(me);
            IPAddress ip;
            var use = IPAddress.TryParse(typed, out ip) && (found.Count == 0 || found.Contains(ip)) ? ip : found.FirstOrDefault();
            e.Result = new object[] { found, use, use == null ? null : Share.List(use) };
        };
        work.RunWorkerCompleted += (s, e) => {
            busy = false;
            theirs.Items.Clear();
            if (e.Error != null) { msg.Text = "一覧を取れませんでした: " + Share.Reason(e.Error); return; }
            var r = (object[])e.Result;
            var found = (System.Collections.Generic.List<IPAddress>)r[0];
            peer.Items.Clear(); foreach (var a in found) peer.Items.Add(a.ToString());
            if (r[1] == null) { msg.Text = "友達が見つかりません"; return; }
            peer.Text = r[1].ToString();
            File.WriteAllText(peerFile, peer.Text);
            var list = (System.Collections.Generic.List<string[]>)r[2];
            foreach (var f in list) theirs.Items.Add(f[0]);
            msg.Text = list.Count > 0 ? list.Count + "個あります" : "公開されているzipはありません";
        };
        work.RunWorkerAsync();
    }

    void Get()
    {
        var name = theirs.SelectedItem as string;
        if (name == null) throw new Exception("一覧からzipを選んでください");
        var target = folder();
        if (target == null) throw new Exception("エクスプローラーで入れ先のフォルダを開いて、上の欄で選んでください");
        IPAddress ip;
        if (!IPAddress.TryParse(peer.Text.Trim(), out ip)) throw new Exception("友達のアドレスを入れてください");
        var answer = MessageBox.Show(FindForm(), ip + " の「" + name + "」を次の場所に入れます\n" + target +
            "\n\n今あるMOD(.jar)を別のフォルダによけますか?\n「はい」よけてから入れる\n「いいえ」そのまま追加する", "HIRe launcher", MessageBoxButtons.YesNoCancel);
        if (answer == DialogResult.Cancel) return;
        var temp = Path.Combine(Path.GetTempPath(), "mylauncher_" + Guid.NewGuid().ToString("N") + ".zip");
        var work = new BackgroundWorker { WorkerReportsProgress = true };
        work.ProgressChanged += (s, e) => msg.Text = "ダウンロード中… " + e.ProgressPercentage + "%";
        work.DoWork += (s, e) => {
            try { Share.Download(ip, name, temp, work.ReportProgress); e.Result = Zip.Unpack(temp, target, answer == DialogResult.Yes); }
            finally { File.Delete(temp); }
        };
        work.RunWorkerCompleted += (s, e) => {
            UseWaitCursor = false; theirs.Enabled = true;
            msg.Text = e.Error == null ? e.Result + "個を入れました" : "失敗しました: " + e.Error.Message;
        };
        UseWaitCursor = true; theirs.Enabled = false; msg.Text = "ダウンロード中…";
        work.RunWorkerAsync();
    }

    Label Title(string t) { return new Label { Text = t, Font = new Font("Yu Gothic UI", 12f, FontStyle.Bold), Height = 26 }; }
    void List_(ListBox l, int x, int y, int w, int h)
    {
        l.BackColor = Theme.Panel; l.ForeColor = Theme.Text; l.BorderStyle = BorderStyle.None; l.IntegralHeight = false; l.HorizontalScrollbar = true;
        l.Height = h; Add(l, x, y, w);
    }
    void Refill() { mine.Items.Clear(); lock (Share.Files) foreach (var f in Share.Files) mine.Items.Add(Path.GetFileName(f)); }
    void Keep() { File.WriteAllLines(saveFile, Share.Files.ToArray(), Encoding.UTF8); }
    void Run(Action a) { try { a(); } catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, "HIRe launcher"); } }
    void Add(Control c, int x, int y, int w) { c.Left = x; c.Top = y; c.Width = w; Controls.Add(c); }
    Button Btn(string t, Action a)
    {
        var b = new Button { Text = t, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(52, 58, 84), ForeColor = Theme.Text };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (s, e) => Run(a); return b;
    }
}
