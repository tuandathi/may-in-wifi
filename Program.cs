using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Win {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NETRESOURCE {
        public int Scope, Type, DisplayType, Usage;
        public string LocalName, RemoteName, Comment, Provider;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct CREDENTIAL {
        public int Flags, Type;
        public string TargetName, Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public int BlobSize;
        public IntPtr Blob;
        public int Persist, AttributeCount;
        public IntPtr Attributes;
        public string TargetAlias, UserName;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct PRINTER_CONNECTION_INFO_1 { public int Flags; public string DriverName; }
    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    public static extern int WNetAddConnection2W(ref NETRESOURCE r, string pass, string user, int flags);
    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    public static extern int WNetCancelConnection2W(string name, int flags, bool force);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool CredWriteW(ref CREDENTIAL c, int flags);
    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool AddPrinterConnection2W(IntPtr hwnd, string name, int level, ref PRINTER_CONNECTION_INFO_1 info);
    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SetDefaultPrinterW(string name);
    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool DeletePrinterConnectionW(string name);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool CredDeleteW(string target, int type, int flags);

    public static void SaveLogin(string host, string user, string pass) {
        byte[] b = Encoding.Unicode.GetBytes(pass);
        IntPtr p = Marshal.AllocHGlobal(b.Length);
        try {
            Marshal.Copy(b, 0, p, b.Length);
            var c = new CREDENTIAL { Type = 2, TargetName = host, UserName = user,
                                     Blob = p, BlobSize = b.Length, Persist = 2 };
            if (!CredWriteW(ref c, 0)) throw new Win32Exception(Marshal.GetLastWin32Error());
        } finally {
            for (int i = 0; i < b.Length; i++) Marshal.WriteByte(p, i, 0);
            Marshal.FreeHGlobal(p);
        }
    }
}

class Problem : Exception { public Problem(string m) : base(m) { } }

static class Work {
    public const string Share = "Canon2900";

    // Cac may chu ma may nay dang in qua. Windows luu ket noi may in thanh khoa ",,PA,Canon2900"
    public static List<string> CurrentHosts() {
        var l = new List<string>();
        using (var k = Registry.CurrentUser.OpenSubKey(@"Printers\Connections"))
            if (k != null)
                foreach (string n in k.GetSubKeyNames()) {
                    string[] p = n.Split(',');
                    if (p.Length == 4 && p[3].Equals(Share, StringComparison.OrdinalIgnoreCase)) l.Add(p[2]);
                }
        return l;
    }

    // Chay tren may phu, ca khi cai moi lan khi doi may chu
    public static void Connect(Key key, bool makeDefault, bool test, IntPtr hwnd, Action<string> say) {
        string host = key.Host, login = host + "\\" + key.User;
        string ipc = "\\\\" + host + "\\IPC$", printer = "\\\\" + host + "\\" + Share;
        say("Đang đăng nhập vào máy " + host + "…");
        Win.WNetCancelConnection2W(ipc, 0, true);
        Win.WNetCancelConnection2W(printer, 0, true);
        var r = new Win.NETRESOURCE { Type = 0, RemoteName = ipc };
        int e = Win.WNetAddConnection2W(ref r, key.Pass, login, 4);
        if (e != 0) throw new Problem(LoginError(e, host));
        Win.SaveLogin(host, login, key.Pass);

        say("Đang thêm máy in. Nếu Windows hỏi cài driver, bấm đồng ý…");
        var info = new Win.PRINTER_CONNECTION_INFO_1();  // Flags 0: cho Windows hien hop thoai cai driver
        if (!Win.AddPrinterConnection2W(hwnd, printer, 1, ref info))  // level bat buoc la 1
            throw new Problem(PrinterError(Marshal.GetLastWin32Error(), host));

        // Chi go may chu cu khi may chu moi da them duoc
        string def = new PrinterSettings().PrinterName ?? "";
        foreach (string old in CurrentHosts()) {
            if (old.Equals(host, StringComparison.OrdinalIgnoreCase)) continue;
            string op = "\\\\" + old + "\\" + Share;
            if (def.Equals(op, StringComparison.OrdinalIgnoreCase)) makeDefault = true;
            Win.DeletePrinterConnectionW(op);
            Win.CredDeleteW(old, 2, 0);
        }
        if (makeDefault) Win.SetDefaultPrinterW(printer);
        if (test) {
            say("Đang in thử…");
            Process.Start(new ProcessStartInfo("rundll32.exe",
                "printui.dll,PrintUIEntry /k /n \"" + printer + "\"") { UseShellExecute = false });
        }
    }

    public static string LoginError(int e, string host) {
        string code = "\n(mã lỗi " + e + ")";
        switch (e) {
            case 86: case 1326: return "Mã này đã cũ (mật khẩu trên máy " + host + " đã đổi). Lấy mã mới ở máy chủ." + code;
            case 51: case 53: case 67: case 1203: case 1231:
                return "Không thấy máy " + host + ". Kiểm tra máy đó có bật và chung WiFi không." + code;
            case 1219: return "Máy này đang mở kết nối khác tới " + host + ". Khởi động lại máy này rồi chạy lại." + code;
            case 1909: return "Tài khoản bị khóa tạm vì nhập sai nhiều lần. Chờ khoảng 10 phút rồi thử lại." + code;
            case 1330: case 1907: return "Mật khẩu của tài khoản này đã hết hạn. Đặt lại ở máy cắm máy in." + code;
            default: return "Không đăng nhập được: " + new Win32Exception(e).Message + code;
        }
    }

    public static string PrinterError(int e, string host) {
        string code = "\n(mã lỗi 0x" + e.ToString("x8") + ")";
        switch (e) {
            case 1223: return "Đã hủy khi Windows hỏi cài driver. Chạy lại và bấm đồng ý." + code;
            case 5: return "Windows không cho thêm máy in. Cần tài khoản quản trị của máy này để cài driver." + code;
            case 0x11b: return "Hai máy lệch bản cập nhật Windows. Chạy Windows Update ở cả hai máy rồi thử lại." + code;
            case 0x709: return "Máy " + host + " chưa chia sẻ máy in tên " + Share + ", hoặc Windows chặn kết nối." + code;
            case 0xbcb: case 1797: return "Không lấy được driver. Cài driver Canon LBP2900 trên máy này rồi chạy lại." + code;
            default: return "Không thêm được máy in: " + new Win32Exception(e).Message + code;
        }
    }

    // Chay tren may cam may in, can quyen quan tri
    const string HostScript = @"
$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'
[Console]::OutputEncoding=[Text.Encoding]::UTF8
try {
  $p=@(Get-CimInstance Win32_Printer | Where-Object { -not $_.Network -and ($_.Name+' '+$_.DriverName) -match 'LBP\s*-?2900' } | Sort-Object WorkOffline)[0]
  if(-not $p){ throw 'Không thấy máy in LBP2900. Kiểm tra cáp và driver.' }
  Set-Printer -Name $p.Name -Shared $true -ShareName 'Canon2900'
  Get-NetConnectionProfile | Where-Object NetworkCategory -eq 'Public' | Set-NetConnectionProfile -NetworkCategory Private
  foreach($g in '@FirewallAPI.dll,-28502','@FirewallAPI.dll,-32752'){
    Get-NetFirewallRule -Group $g | Where-Object { $_.Profile -match 'Private' } | Enable-NetFirewallRule }
  powercfg /change standby-timeout-ac 0
  $s=ConvertTo-SecureString $env:MAYIN_PASS -AsPlainText -Force
  if(Get-LocalUser -Name mayin -ErrorAction SilentlyContinue){
    Set-LocalUser -Name mayin -Password $s -PasswordNeverExpires $true; Enable-LocalUser -Name mayin
  } else {
    New-LocalUser -Name mayin -Password $s -PasswordNeverExpires -Description 'Chi dung de in qua mang' | Out-Null
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member mayin
  }
} catch { [Console]::Out.Write('LOI:'+$_.Exception.Message); exit 1 }";

    public static void Setup(string pass, Action<string> say) {
        say("Đang chia sẻ máy in…");
        var i = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " +
            Convert.ToBase64String(Encoding.Unicode.GetBytes(HostScript))) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8 };
        i.EnvironmentVariables["MAYIN_PASS"] = pass;
        using (var p = Process.Start(i)) {
            string o = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) {
                int k = o.IndexOf("LOI:");
                throw new Problem(k >= 0 ? o.Substring(k + 4) : "Không cài được (mã " + p.ExitCode + ")");
            }
        }
    }
}

class MainForm : Form {
    enum Page { Choose, Host, Client }
    static readonly Color Green = Color.FromArgb(23, 96, 63), Red = Color.FromArgb(168, 32, 24);
    readonly Page page;
    readonly TextBox tPass = new TextBox(), tKey = new TextBox();
    readonly CheckBox cDefault = new CheckBox(), cTest = new CheckBox();
    readonly Button go = new Button(), copy = new Button();
    readonly Label status = new Label();
    readonly float zoom;
    int y = 20;

    MainForm(Page page) {
        this.page = page;
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None;  // tu nhan ti le trong Put, de khong bi phong to 2 lan
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) zoom = g.DpiX / 96f;
        Font = new Font("Segoe UI", 10f);
        BackColor = Color.White;
        Text = "Máy in WiFi - Canon LBP2900 (v" + Updater.Current + ")";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        if (page == Page.Choose) BuildChoose();
        else if (page == Page.Host) BuildHost();
        else BuildClient();
        ClientSize = new Size(Z(440), Z(y + 8));
        ResumeLayout(false);
    }
    public static MainForm Start(bool host) { return new MainForm(host ? Page.Host : Page.Choose); }

    void BuildChoose() {
        Title("Máy này là máy nào?");
        var h = new Button(); Style(h, "Máy chủ (đang cắm máy in)", true);
        h.Click += delegate { ToHost(); };
        Put(h, 52, 4);
        Put(Hint("Chia sẻ máy in và tạo mã kết nối."), 34, 8);
        var c = new Button(); Style(c, "Máy phụ (muốn in nhờ)", true);
        c.Click += delegate {
            Hide();
            using (var f = new MainForm(Page.Client)) f.ShowDialog();
            Close();
        };
        Put(c, 52, 4);
        Put(Hint("Dán mã của máy chủ để cài mới, hoặc để đổi sang máy chủ khác."), 34, 4);
        Put(status, 40, 0);
        Shown += delegate { AutoUpdate(); };
    }

    void BuildHost() {
        string saved = Saved.Load();
        Title("Máy chủ: " + Environment.MachineName);
        Put(Hint("Chương trình sẽ chia sẻ máy in, đặt mạng đang dùng là Private, tắt tự ngủ khi cắm điện " +
                 "và tạo tài khoản \"mayin\". Chỉ dùng ở WiFi nhà hoặc văn phòng."), 62, 8);
        Put(new Label { Text = "Mật khẩu cho máy phụ (có thể sửa)" }, 22, 2);
        tPass.Text = saved ?? Key.NewPassword();
        Put(tPass, 27, 14);
        Style(go, "Cài đặt và tạo mã", true);
        go.Click += delegate { RunHost(); };
        Put(go, 44, 10);
        Put(status, 66, 4);
        Put(new Label { Text = "Mã kết nối cho các máy phụ" }, 22, 2);
        KeyBox(true);
        Style(copy, "Sao chép mã", false);
        copy.Click += delegate { CopyKey(); };
        copy.Enabled = false;
        Put(copy, 38, 4);
        Put(Hint("Mã chứa mật khẩu. Chỉ gửi cho người được phép in."), 24, 4);
        if (saved != null) {
            ShowKey(saved);
            Say("Máy này đã cài rồi. Mã đang dùng ở bên dưới.", Green);
        }
        ActiveControl = go;
    }

    void BuildClient() {
        var now = Work.CurrentHosts();
        Title(now.Count > 0 ? "Cập nhật máy chủ" : "Cài máy phụ");
        Put(Hint(now.Count > 0
            ? "Máy này đang in qua máy " + string.Join(", ", now.ToArray()) + ". Dán mã mới để đổi; kết nối cũ sẽ được gỡ sau khi mã mới chạy được."
            : "Trên máy chủ, mở chương trình này và bấm \"Sao chép mã\", rồi dán vào đây."), 44, 8);
        Put(new Label { Text = "Mã kết nối" }, 22, 2);
        KeyBox(false);
        cTest.Text = "In thử 1 trang sau khi xong"; cTest.Checked = true; Put(cTest, 26, 4);
        cDefault.Text = "Đặt làm máy in mặc định"; Put(cDefault, 26, 12);
        Style(go, now.Count > 0 ? "Cập nhật" : "Cài đặt", true);
        go.Click += delegate { RunClient(); };
        Put(go, 44, 10);
        Put(status, 88, 4);
        Shown += delegate {
            // Vua chep ma o cho khac thi dien san
            try { var k = Key.Find(Clipboard.GetText()); if (k != null) tKey.Text = k.ToString(); } catch (Exception) { }
            tKey.Focus(); tKey.SelectionStart = tKey.TextLength;
        };
    }

    void Title(string s) { Put(new Label { Text = s, Font = new Font("Segoe UI", 16f, FontStyle.Bold) }, 36, 4); }
    Label Hint(string s) { return new Label { Text = s, ForeColor = Color.DimGray }; }
    void KeyBox(bool readOnly) {
        tKey.Multiline = true; tKey.ReadOnly = readOnly; tKey.BackColor = Color.White;
        tKey.Font = new Font("Consolas", 10f);
        Put(tKey, 66, 10);
    }
    void Style(Button b, string text, bool main) {
        b.Text = text; b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Green; b.FlatAppearance.BorderSize = main ? 0 : 1;
        b.BackColor = main ? Green : Color.White; b.ForeColor = main ? Color.White : Green;
        b.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
    }
    int Z(int n) { return (int)Math.Round(n * zoom); }
    void Put(Control c, int h, int gap) {
        c.SetBounds(Z(24), Z(y), Z(392), Z(h));
        Controls.Add(c);
        y += h + gap;
    }
    void Say(string s, Color c) {
        if (InvokeRequired) { Invoke((Action)delegate { Say(s, c); }); return; }
        status.Text = s; status.ForeColor = c;
    }

    void ToHost() {
        try {
            Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--host") { Verb = "runas", UseShellExecute = true });
            Close();
        } catch (Win32Exception) { Say("Cần bấm Yes khi Windows hỏi quyền.", Red); }
    }

    // Loi mang hay GitHub khong duoc lam phien nguoi dung: bo qua, lan sau mo lai se thu tiep
    void AutoUpdate() {
        Background(delegate {
            try {
                var r = Updater.Check();
                if (r == null) return;
                byte[] b = Updater.Download(r);
                Invoke((Action)delegate {
                    if (!Visible) return;  // da chon viec khac thi de lan sau
                    Updater.InstallAndRestart(b);
                    Close();
                });
            } catch (Exception) { }
        });
    }

    static void Background(ThreadStart f) {
        var th = new Thread(f) { IsBackground = true };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
    }

    void ShowKey(string pass) {
        tKey.Text = new Key { Host = Environment.MachineName, User = "mayin", Pass = pass }.ToString();
        copy.Enabled = true;
    }
    bool CopyKey() {
        try { Clipboard.SetText(tKey.Text); Say("Đã sao chép mã. Dán vào các máy phụ.", Green); return true; }
        catch (ExternalException) { Say("Chưa sao chép được, bấm \"Sao chép mã\" lại.", Red); return false; }
    }

    void Job(ThreadStart work) {
        go.Enabled = false;
        Background(delegate {
            try { work(); }
            catch (Problem e) { Say(e.Message, Red); }
            catch (Exception e) { Say("Lỗi: " + e.Message, Red); }
            finally { try { Invoke((Action)delegate { go.Enabled = true; }); } catch (InvalidOperationException) { } }
        });
    }

    void RunHost() {
        string p = tPass.Text;
        if (p.Trim() == "") { Say("Nhập mật khẩu.", Red); return; }
        Job(delegate {
            Work.Setup(p, delegate (string s) { Say(s, Color.DimGray); });
            Saved.Store(p);
            Invoke((Action)delegate {
                ShowKey(p);
                if (CopyKey()) Say("Xong. Mã đã được sao chép, chỉ việc dán vào các máy phụ.", Green);
            });
        });
    }

    void RunClient() {
        var k = Key.Find(tKey.Text);
        if (k == null) { Say("Mã không đúng hoặc bị thiếu. Sao chép lại toàn bộ mã ở máy chủ.", Red); return; }
        bool d = cDefault.Checked, t = cTest.Checked;
        IntPtr hwnd = Handle;
        Job(delegate {
            Work.Connect(k, d, t, hwnd, delegate (string s) { Say(s, Color.DimGray); });
            Say("Xong. Đang in qua máy " + k.Host + ". Từ giờ bấm Ctrl+P và chọn " + Work.Share + ".", Green);
        });
    }
}

static class Program {
    [STAThread]
    static void Main(string[] a) {
        Updater.CleanUp();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(MainForm.Start(a.Length > 0 && a[0] == "--host"));
    }
}
