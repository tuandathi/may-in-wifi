using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Moi lan mo chuong trinh: xem GitHub Releases co ban moi hon khong, tai ve, kiem tra SHA-256 roi thay file.
static class Updater {
    const string Asset = "MayInWiFi.exe";
#if TEST
    const string Api = "http://127.0.0.1:8099/latest";
#else
    const string Api = "https://api.github.com/repos/tuandathi/may-in-wifi/releases/latest";
#endif
    static string Exe { get { return Application.ExecutablePath; } }

    public static Version Current { get { return Trim(Assembly.GetExecutingAssembly().GetName().Version); } }
    static Version Trim(Version v) { return new Version(v.Major, v.Minor, Math.Max(v.Build, 0)); }

    public static void CleanUp() {
        try { File.Delete(Exe + ".old"); } catch (Exception) { }  // ban cu co the chua thoat han, lan sau xoa
    }

    class Client : WebClient {
        protected override WebRequest GetWebRequest(Uri u) {
            var r = base.GetWebRequest(u);
            r.Timeout = 8000;
            ((HttpWebRequest)r).UserAgent = "MayInWiFi";
            return r;
        }
    }

    public class Release { public Version Version; public string Url, Sha256; }

    // null = khong co ban moi
    public static Release Check() {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        string json;
        using (var c = new Client { Encoding = Encoding.UTF8 }) json = c.DownloadString(Api);
        var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
        Version v;
        if (!Version.TryParse(((string)d["tag_name"]).TrimStart('v'), out v) || Trim(v) <= Current) return null;
        foreach (Dictionary<string, object> a in (object[])d["assets"]) {
            if ((string)a["name"] != Asset) continue;
            string digest = a.ContainsKey("digest") ? a["digest"] as string : null;
            if (digest == null || !digest.StartsWith("sha256:")) return null;
            return new Release { Version = Trim(v), Url = (string)a["browser_download_url"], Sha256 = digest.Substring(7) };
        }
        return null;
    }

    public static byte[] Download(Release r) {
        byte[] b;
        using (var c = new Client()) b = c.DownloadData(r.Url);
        using (var h = SHA256.Create())
            if (!BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").Equals(r.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("sai SHA-256");
        return b;
    }

    // Windows cho doi ten file .exe dang chay, nen doi ten ban cu roi dat ban moi vao cho cu
    public static void InstallAndRestart(byte[] b) {
        string fresh = Exe + ".new", old = Exe + ".old";
        File.WriteAllBytes(fresh, b);
        File.Delete(old);
        File.Move(Exe, old);
        try { File.Move(fresh, Exe); }
        catch { File.Move(old, Exe); throw; }
        Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = false });
    }
}
