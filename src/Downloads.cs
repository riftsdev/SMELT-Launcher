using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SmeltLauncher
{
    sealed class ReleaseFile
    {
        public string browser_download_url { get; set; }
        public string digest { get; set; }
    }
    sealed class ReleaseInfo
    {
        public List<ReleaseFile> assets { get; set; }
    }

    sealed partial class Launcher
    {
        internal static Uri ReleaseEndpoint(Game game)
        {
            Uri link;
            if (!game.Has("windows") || !Uri.TryCreate(game.links["windows"], UriKind.Absolute, out link) ||
                link.Scheme != "https" || link.Host != "github.com" || !link.IsDefaultPort ||
                link.UserInfo.Length != 0)
                return null;
            var pieces = link.AbsolutePath.Trim('/').Split('/');
            if (pieces.Length != 6 || pieces[2] != "releases" || pieces[3] != "download" ||
                !String.Equals(pieces[0] + "/" + pieces[1], game.github_repo, StringComparison.OrdinalIgnoreCase))
                return null;
            if (!Regex.IsMatch(pieces[0], @"\A[\w.-]+\z") || !Regex.IsMatch(pieces[1], @"\A[\w.-]+\z"))
                return null;
            return new Uri("https://api.github.com/repos/" + game.github_repo + "/releases/tags/" + pieces[4]);
        }
        internal static async Task<string> ExpectedHash(HttpClient http, Game game, CancellationToken ct)
        {
            string official;
            if (game.sha256 != null && game.sha256.TryGetValue("windows", out official))
            {
                if (!Transfer.Digest(official))
                    throw new InvalidDataException("Hash oficial inválido.");
                return official;
            }
            var endpoint = ReleaseEndpoint(game);
            if (endpoint == null)
                return null;
            using (var req = new HttpRequestMessage(HttpMethod.Get, endpoint))
            {
                req.Headers.UserAgent.ParseAdd("SMELT-Launcher/0.2");
                using (var res = await http.SendAsync(req, ct))
                {
                    res.EnsureSuccessStatusCode();
                    var release =
                        new JavaScriptSerializer().Deserialize<ReleaseInfo>(await res.Content.ReadAsStringAsync());
                    var asset = (release.assets ?? new List<ReleaseFile>())
                                    .FirstOrDefault(x => x.browser_download_url == game.links["windows"]);
                    if (asset == null)
                        throw new IOException("O arquivo não consta na versão oficial.");
                    if (String.IsNullOrEmpty(asset.digest))
                        return null;
                    if (!asset.digest.StartsWith("sha256:") || !Transfer.Digest(asset.digest.Substring(7)))
                        throw new InvalidDataException("Digest oficial desconhecido.");
                    return asset.digest.Substring(7);
                }
            }
        }
        async Task Download()
        {
            var game = selected;
            if (game == null || !game.Has("windows") || cancellation != null)
                return;
            if (MessageBox.Show("Baixar " + game.title + " para o computador?", "Download SMELT",
                                MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;
            cancellation = new CancellationTokenSource();
            var ct = cancellation.Token;
            UpdateButtons();
            progress.Value = 0;
            try
            {
                SetStatus("Consultando a distribuição e o SHA-256 oficial…");
                string expected = await ExpectedHash(api, game, ct);
                string dir = GameDir(game.id);
                var update = new Progress<TransferProgress>(
                    p =>
                    {
                        if (cancellation == null || ct.IsCancellationRequested)
                            return;
                        progress.Style = p.Total.HasValue ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee;
                        if (p.Total.HasValue)
                            progress.Value = (int)Math.Min(100, p.Received * 100 / p.Total.Value);
                        string eta =
                            p.Total.HasValue && p.Rate > 0
                                ? "  ·  " +
                                      TimeSpan.FromSeconds(Math.Min(3599999, (p.Total.Value - p.Received) / p.Rate))
                                          .ToString(@"hh\:mm\:ss") +
                                      " restantes"
                                : "";
                        SetStatus(game.title + "  ·  " + SizeText(p.Received) +
                                  (p.Total.HasValue ? " / " + SizeText(p.Total.Value) : "") + "  ·  " +
                                  SizeText((long)p.Rate) + "/s" + eta);
                    });
                using (var http = new HttpClient(
                           new HttpClientHandler { AllowAutoRedirect = false,
                                                   UseCookies = false }) { Timeout = Timeout.InfiniteTimeSpan })
                {
                    var file = await Transfer.Fetch(
                        http, new Uri(BaseUrl + "/download/" + Uri.EscapeDataString(game.id) + "/windows"), game, dir,
                        expected, update, ct);
                    try
                    {
                        ct.ThrowIfCancellationRequested();
                        string dest = Path.Combine(dir, file.Name), backup = null;
                        bool prior = File.Exists(dest);
                        if (prior && MessageBox.Show("Substituir o download local " + file.Name + "?", "SMELT",
                                                     MessageBoxButtons.YesNo) != DialogResult.Yes)
                        {
                            SetStatus("Download anterior preservado.");
                            return;
                        }
                        MarkInternet(file.Temp);
                        if (prior)
                        {
                            backup = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".bak");
                            File.Replace(file.Temp, dest, backup);
                        }
                        else
                            File.Move(file.Temp, dest);
                        var before = records.ToList();
                        try
                        {
                            records.RemoveAll(
                                r => r.id == game.id &&
                                     String.Equals(r.filename, file.Name, StringComparison.OrdinalIgnoreCase));
                            records.Insert(
                                0, new DownloadRecord { id = game.id, title = game.title, version = game.version,
                                                        filename = file.Name, bytes = file.Bytes, sha256 = file.Hash,
                                                        officialHash = expected,
                                                        date = DateTime.Now.ToString("dd/MM/yyyy HH:mm") });
                            SaveState();
                        }
                        catch
                        {
                            records = before;
                            if (prior)
                                File.Replace(backup, dest, null);
                            else
                                File.Delete(dest);
                            throw;
                        }
                        if (backup != null)
                            File.Delete(backup);
                        progress.Value = 100;
                        RenderList();
                        SetStatus(expected == null ? "Download concluído. Apenas SHA-256 local disponível."
                                                   : "Download concluído. SHA-256 oficial conferido.");
                    }
                    finally
                    {
                        File.Delete(file.Temp);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                SetStatus("Download cancelado. Ao baixar novamente, o launcher tentará retomar.");
            }
            catch (Exception e)
            {
                SetStatus("Falha no download: " + e.Message);
            }
            finally
            {
                progress.Style = ProgressBarStyle.Continuous;
                cancellation.Dispose();
                cancellation = null;
                UpdateButtons();
                if (closing)
                    Close();
            }
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation,
                                                uint flags, IntPtr template);
        internal static FileStream ZoneStream(string path, bool write)
        {
            var handle = CreateFile(path + ":Zone.Identifier", write ? 0x40000000u : 0x80000000u, 1, IntPtr.Zero,
                                    write ? 2u : 3u, 0, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new IOException("Falha ao acessar a marca de origem do Windows.", new Win32Exception(error));
            }
            return new FileStream(handle, write ? FileAccess.Write : FileAccess.Read);
        }
        internal static void MarkInternet(string path)
        {
            // Keep Windows attachment provenance for both downloaded and extracted files.
            using (var stream = ZoneStream(path, true)) using (var writer = new StreamWriter(stream, Encoding.ASCII))
                writer.Write("[ZoneTransfer]\r\nZoneId=3\r\n");
        }
    }
}
