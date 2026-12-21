using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows.Forms;

class ShareForm : Form
{
    readonly ListBox mine = new ListBox(), theirs = new ListBox();
    readonly ComboBox peer = new ComboBox();
    readonly CheckBox publish = new CheckBox();
    readonly Label msg = new Label();
    readonly string saveFile, targetFolder;

    public ShareForm(string dataDir, string folder, Font font)
    {
        saveFile = Path.Combine(dataDir, "shared.txt"); targetFolder = folder;
        var peerFile = Path.Combine(dataDir, "peer.txt");
        Text = "Radmin VPNで共有"; Font = font; ClientSize = new Size(640, 500);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterParent;

        var me = Share.MyAddress();
        Add(new Label { Text = me == null ? "Radmin VPNが見つかりません。接続してから開き直してください" : "自分のアドレス: " + me }, 12, 10, 610);
        publish.Text = "下のzipを公開する(ランチャーを閉じると止まります)";
        publish.Checked = Share.Running; publish.Enabled = me != null;
        Add(publish, 12, 36, 610);
        publish.CheckedChanged += (s, e) => Run(() => { if (publish.Checked) Share.Start(me); else Share.Stop(); });

        lock (Share.Files)
        {
            if (Share.Files.Count == 0 && File.Exists(saveFile)) Share.Files.AddRange(File.ReadAllLines(saveFile, Encoding.UTF8).Where(File.Exists));
        }
        Add(mine, 12, 66, 450); mine.Height = 100; Refill();
        Add(Btn("zipを追加", () => {
            using (var d = new OpenFileDialog { Filter = "zip|*.zip", Multiselect = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                lock (Share.Files)
                    foreach (var f in d.FileNames)
                        if (!Share.Files.Any(x => Path.GetFileName(x) == Path.GetFileName(f))) Share.Files.Add(f);
                Keep(); Refill();
            }
        }), 474, 66, 150);
        Add(Btn("公開から外す", () => {
            if (mine.SelectedIndex < 0) return;
            lock (Share.Files) Share.Files.RemoveAt(mine.SelectedIndex);
            Keep(); Refill();
        }), 474, 106, 150);

        Add(new Label { Text = "友達のアドレス" }, 12, 190, 120);
        Add(peer, 136, 186, 200);
        if (File.Exists(peerFile)) peer.Text = File.ReadAllText(peerFile).Trim();
        Add(Btn("自動で探す", () => {
            if (me == null) throw new Exception("Radmin VPNが見つかりません");
            var found = Share.Find(me);
            peer.Items.Clear(); foreach (var a in found) peer.Items.Add(a.ToString());
            if (found.Count > 0) peer.SelectedIndex = 0;
            msg.Text = found.Count > 0 ? found.Count + "人見つかりました" : "見つかりません。アドレスを直接入れてください";
        }), 346, 184, 130);
        Add(Btn("一覧を見る", () => {
            var list = Share.List(Ip());
            theirs.Items.Clear(); foreach (var f in list) theirs.Items.Add(f[0]);
            File.WriteAllText(peerFile, peer.Text.Trim());
            msg.Text = list.Count > 0 ? list.Count + "個あります" : "公開されているzipはありません";
        }), 486, 184, 138);
        Add(theirs, 12, 226, 612); theirs.Height = 180;
        var get = Btn("ダウンロードして解凍", Get);
        Add(get, 12, 418, 612);
        Add(msg, 12, 460, 612);
        msg.Text = "解凍先: " + (folder ?? "フォルダが開かれていません");
    }

    void Get()
    {
        var name = theirs.SelectedItem as string;
        if (name == null) throw new Exception("一覧からzipを選んでください");
        if (targetFolder == null) throw new Exception("エクスプローラーで入れ先のフォルダを開いてから、この画面を開き直してください");
        var ip = Ip();
        var answer = MessageBox.Show(this, ip + " の「" + name + "」を次の場所に入れます\n" + targetFolder +
            "\n\n今あるMOD(.jar)を別のフォルダによけますか?\n「はい」よけてから入れる\n「いいえ」そのまま追加する", Text, MessageBoxButtons.YesNoCancel);
        if (answer == DialogResult.Cancel) return;
        var temp = Path.Combine(Path.GetTempPath(), "mylauncher_" + Guid.NewGuid().ToString("N") + ".zip");
        var work = new BackgroundWorker();
        work.DoWork += (s, e) => {
            try { Share.Download(ip, name, temp); e.Result = Zip.Unpack(temp, targetFolder, answer == DialogResult.Yes); }
            finally { File.Delete(temp); }
        };
        work.RunWorkerCompleted += (s, e) => {
            UseWaitCursor = false; theirs.Enabled = true;
            msg.Text = e.Error == null ? e.Result + "個を入れました" : "失敗しました: " + e.Error.Message;
        };
        UseWaitCursor = true; theirs.Enabled = false; msg.Text = "ダウンロード中…";
        work.RunWorkerAsync();
    }

    IPAddress Ip()
    {
        IPAddress a;
        if (!IPAddress.TryParse(peer.Text.Trim(), out a)) throw new Exception("友達のアドレスを入れてください");
        return a;
    }
    void Refill() { mine.Items.Clear(); foreach (var f in Share.Files) mine.Items.Add(Path.GetFileName(f)); }
    void Keep() { File.WriteAllLines(saveFile, Share.Files.ToArray(), Encoding.UTF8); }
    void Run(Action a) { try { a(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); } }
    void Add(Control c, int x, int y, int w) { c.Left = x; c.Top = y; c.Width = w; Controls.Add(c); }
    Button Btn(string t, Action a) { var b = new Button { Text = t, Height = 32 }; b.Click += (s, e) => Run(a); return b; }
}
