using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SmeltLauncher
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                    "SMELT", "Launcher");
            Directory.CreateDirectory(root);
            FileStream instance;
            try
            {
                instance = new FileStream(Path.Combine(root, "session.lock"), FileMode.OpenOrCreate,
                                          FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                MessageBox.Show("O SMELT Launcher já está aberto.", "SMELT");
                return;
            }
            using (instance) using (var window = new Launcher()) Application.Run(window);
        }
    }
    sealed partial class Launcher : Form
    {
        const string BaseUrl = "https://smelt.kg-digital-studio.workers.dev";
        readonly string root;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 4000000 };
        readonly HttpClient api;
        readonly Action<Uri> openBrowser;
        List<Game> catalog = new List<Game>(), library = new List<Game>(), favorites = new List<Game>();
        List<DownloadRecord> records = new List<DownloadRecord>();
        CardGrid grid;
        CoverCache art;
        Feature hero;
        Label section, account, status, count;
        TextBox search;
        Button connect, sync, download, cancel, install, web, play;
        ProgressBar progress;
        FlowLayoutPanel actions;
        CheckBox economy;
        readonly Dictionary<string, Button> navigation = new Dictionary<string, Button>();
        string view = "store", token = "";
        Game selected;
        DownloadRecord local;
        User player;
        CancellationTokenSource cancellation;
        bool loading, accountBusy, closing, installing;
        Dictionary<string, Installation> installations = new Dictionary<string, Installation>();
        string Downloads
        {
            get {
                return Path.Combine(root, "Downloads");
            }
        }
        string State
        {
            get {
                return Path.Combine(root, "downloads.json");
            }
        }
        string TokenFile
        {
            get {
                return Path.Combine(root, "device.bin");
            }
        }
        public Launcher()
            : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SMELT",
                                "Launcher"),
                   new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }, true)
        {
        }
        internal Launcher(string dataRoot, HttpMessageHandler transport, bool online, Action<Uri> browser = null)
        {
            openBrowser =
                browser ?? (u => Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }));
            root = dataRoot;
            api = new HttpClient(transport) { Timeout = TimeSpan.FromSeconds(25),
                                              MaxResponseContentBufferSize = 4000000 };
            Text = "SMELT Launcher | Alpha 0.2";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = PaintKit.Ink;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 10);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(760, 590);
            Size = new Size(1180, 790);
            Directory.CreateDirectory(Downloads);
            LoadLocal();
            LoadInstalls();
            art = new CoverCache(Path.Combine(root, "Covers"));
            BuildUI();
            Shown += async (s, e) =>
            {
                if (online)
                {
                    await RefreshCatalog();
                    if (!closing && !String.IsNullOrEmpty(token))
                        await Sync(false);
                }
            };
            FormClosing += (s, e) =>
            {
                if (installing)
                {
                    e.Cancel = true;
                    SetStatus("Aguarde o fim da operação de instalação.");
                    return;
                }
                if (cancellation != null)
                {
                    closing = true;
                    e.Cancel = true;
                    cancellation.Cancel();
                    return;
                }
                closing = true;
            };
            FormClosed += (s, e) =>
            {
                api.Dispose();
                art.Dispose();
            };
        }
        void SetStatus(string s)
        {
            status.Text = s;
        }
        internal static bool IsId(string id)
        {
            return id != null && Regex.IsMatch(id, @"\A[A-Za-z0-9-]{1,100}\z");
        }
        void Browser(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" ||
                u.Host != "smelt.kg-digital-studio.workers.dev" || !u.IsDefaultPort || u.UserInfo.Length != 0)
                return;
            try
            {
                openBrowser(u);
            }
            catch (Exception e)
            {
                SetStatus(e.Message);
            }
        }
        void BrowserFolder(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
            }
            catch (Exception e)
            {
                SetStatus(e.Message);
            }
        }
        async Task<T> Call<T>(string path, bool post = false, string auth = null)
        {
            using (var req = new HttpRequestMessage(post ? HttpMethod.Post : HttpMethod.Get, BaseUrl + path))
            {
                if (post)
                    req.Content = new StringContent("{}", Encoding.UTF8, "application/json");
                if (!String.IsNullOrEmpty(auth))
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth);
                using (var r = await api.SendAsync(req))
                {
                    var body = await r.Content.ReadAsStringAsync();
                    if (auth != null &&
                        (r.StatusCode == HttpStatusCode.Unauthorized || r.StatusCode == HttpStatusCode.Forbidden))
                        throw new UnauthorizedAccessException("Autorização expirada ou revogada.");
                    if (!r.IsSuccessStatusCode)
                        throw new HttpRequestException("SMELT respondeu HTTP " + (int)r.StatusCode);
                    return json.Deserialize<T>(body);
                }
            }
        }
        void LoadLocal()
        {
            try
            {
                if (File.Exists(State))
                    records =
                        json.Deserialize<List<DownloadRecord>>(File.ReadAllText(State)) ?? new List<DownloadRecord>();
                records =
                    records
                        .Where(r => r != null && IsId(r.id) && SafeFilename(r.filename) && File.Exists(RecordPath(r)))
                        .ToList();
            }
            catch
            {
                records = new List<DownloadRecord>();
            }
            try
            {
                if (File.Exists(TokenFile))
                    token = Encoding.UTF8.GetString(
                        ProtectedData.Unprotect(File.ReadAllBytes(TokenFile), null, DataProtectionScope.CurrentUser));
                if (!Regex.IsMatch(token, @"\A[a-f0-9]{64}\z"))
                    token = "";
            }
            catch
            {
                token = "";
            }
        }
        void SaveToken()
        {
            if (String.IsNullOrEmpty(token))
            {
                if (File.Exists(TokenFile))
                    File.Delete(TokenFile);
            }
            else
                File.WriteAllBytes(TokenFile, ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null,
                                                                    DataProtectionScope.CurrentUser));
        }
        void SaveState()
        {
            var tmp = State + ".tmp";
            File.WriteAllText(tmp, json.Serialize(records), new UTF8Encoding(false));
            if (File.Exists(State))
                File.Replace(tmp, State, null);
            else
                File.Move(tmp, State);
        }
        async Task RefreshCatalog()
        {
            if (loading)
                return;
            loading = true;
            try
            {
                SetStatus("Consultando catálogo oficial...");
                var c = await Call<Catalog>("/api/games");
                catalog = (c.games ?? new List<Game>()).Where(x => x != null && IsId(x.id)).ToList();
                RenderList();
                SetStatus(catalog.Count + " jogo(s) publicado(s). Catálogo atualizado.");
            }
            catch (Exception e)
            {
                SetStatus("Não foi possível consultar a loja: " + e.Message);
            }
            finally
            {
                loading = false;
            }
        }
        async Task Pair()
        {
            if (accountBusy)
                return;
            accountBusy = true;
            UpdateButtons();
            try
            {
                if (!String.IsNullOrEmpty(token))
                {
                    SetStatus("Já existe uma conexão. Verifique ou desconecte antes de conectar outra.");
                    return;
                }
                var p = await Call<Pairing>("/api/launcher/start", true);
                if (!Regex.IsMatch(p.token ?? "", @"\A[a-f0-9]{64}\z") ||
                    !Regex.IsMatch(p.code ?? "", @"\A[a-f0-9]{32}\z"))
                    throw new Exception("Resposta de conexão inválida.");
                token = p.token;
                try
                {
                    SaveToken();
                }
                catch
                {
                    token = "";
                    throw;
                }
                account.Text = "Código: " + p.code;
                Browser(BaseUrl + "/launcher?code=" + p.code);
                SetStatus("Autorize no navegador e clique em Sincronizar.");
            }
            catch (Exception e)
            {
                SetStatus(e.Message);
            }
            finally
            {
                accountBusy = false;
                UpdateButtons();
            }
        }
        async Task Sync(bool verbose)
        {
            if (accountBusy)
                return;
            if (String.IsNullOrEmpty(token))
            {
                if (verbose)
                    SetStatus("Conecte sua conta para sincronizar.");
                return;
            }
            accountBusy = true;
            UpdateButtons();
            try
            {
                var r = await Call<Library>("/api/launcher/library", false, token);
                if (r.pending)
                {
                    SetStatus("Aguardando autorização no navegador.");
                    return;
                }
                if (r.user == null)
                    throw new InvalidDataException("Conta indisponível.");
                library = r.library ?? new List<Game>();
                favorites = r.favorites ?? new List<Game>();
                player = r.user;
                account.Text = (r.user.display_name ?? r.user.username) + " · @" + r.user.username;
                RenderList();
                SetStatus("Biblioteca e favoritos sincronizados.");
            }
            catch (UnauthorizedAccessException)
            {
                ForgetAccount();
                SetStatus("O dispositivo perdeu a autorização. Conecte a conta novamente.");
            }
            catch (Exception e)
            {
                SetStatus("Não foi possível sincronizar: " + e.Message);
            }
            finally
            {
                accountBusy = false;
                UpdateButtons();
            }
        }
        void ForgetAccount()
        {
            token = "";
            player = null;
            library.Clear();
            favorites.Clear();
            account.Text = "Perfil local";
            RenderList();
            try
            {
                SaveToken();
            }
            catch (IOException ex)
            {
                SetStatus(ex.Message);
            }
        }
        async Task Disconnect()
        {
            if (accountBusy)
                return;
            accountBusy = true;
            UpdateButtons();
            try
            {
                if (!String.IsNullOrEmpty(token))
                {
                    try
                    {
                        await Call<Dictionary<string, object>>("/api/launcher/disconnect", true, token);
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                    catch (HttpRequestException)
                    {
                        if (MessageBox.Show("O servidor não confirmou a revogação. Desconectar localmente? Você " +
                                            "pode revogar o dispositivo na página da conta.",
                                            "SMELT", MessageBoxButtons.YesNo) != DialogResult.Yes)
                            return;
                    }
                    catch (TaskCanceledException)
                    {
                        SetStatus("O servidor não confirmou a revogação. Tente novamente.");
                        return;
                    }
                }
                ForgetAccount();
                SetStatus("Dispositivo desconectado.");
            }
            catch (Exception e)
            {
                SetStatus(e.Message);
            }
            finally
            {
                accountBusy = false;
                UpdateButtons();
            }
        }
        string GameDir(string id)
        {
            if (!IsId(id))
                throw new IOException("ID inválido.");
            return Path.Combine(Downloads, id);
        }
        string RecordDir(DownloadRecord r)
        {
            return GameDir(r.id);
        }
        string RecordPath(DownloadRecord r)
        {
            if (!SafeFilename(r.filename))
                throw new IOException("Nome inválido.");
            return Path.Combine(RecordDir(r), r.filename);
        }
        internal static bool SafeFilename(string s)
        {
            return !String.IsNullOrWhiteSpace(s) && s.Length <= 180 &&
                   s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && s == Path.GetFileName(s) && s != "." &&
                   s != ".." && !s.EndsWith(".") && !s.EndsWith(" ") &&
                   !Regex.IsMatch(s, "^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\\.|$)", RegexOptions.IgnoreCase);
        }
        static string SizeText(long n)
        {
            return (n / 1048576.0).ToString("0.0") + " MB";
        }
        void DeleteLocal()
        {
            if (local == null)
                return;
            var r = local;
            if (MessageBox.Show("Excluir somente o arquivo baixado? Isso não desinstala um jogo já instalado.",
                                "SMELT", MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;
            try
            {
                File.Delete(RecordPath(r));
                records.Remove(r);
                SaveState();
                RenderList();
                SetStatus("Arquivo excluído.");
            }
            catch (Exception e)
            {
                SetStatus(e.Message);
            }
        }
    }
}
