using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SmeltLauncher
{
    sealed class Transport : HttpMessageHandler
    {
        readonly Func<HttpRequestMessage, HttpResponseMessage> handle;
        public Transport(Func<HttpRequestMessage, HttpResponseMessage> handle)
        {
            this.handle = handle;
        }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var response = handle(request);
            response.RequestMessage = request;
            return Task.FromResult(response);
        }
    }
    static partial class Checks
    {
        static int count;
        static void Check(bool ok, string label)
        {
            if (!ok)
                throw new Exception("FAILED: " + label);
            Console.WriteLine("PASS " + label);
            count++;
        }
        static void Reject(Action fn, string label)
        {
            try
            {
                fn();
            }
            catch (InvalidDataException)
            {
                Check(true, label);
                return;
            }
            throw new Exception("Accepted: " + label);
        }
        static T Field<T>(Launcher l, string name)
        {
            return (T) typeof(Launcher).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l);
        }
        static object Call(Launcher l, string name, params object[] args)
        {
            return typeof(Launcher).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, args);
        }
        static readonly Uri start = new Uri("https://store.example/download/test/windows");
        static readonly byte[] data = Encoding.UTF8.GetBytes("smelt package contents");
        static Game Game()
        {
            return new Game { id = "test", title = "Game", version = "1", github_repo = "smelt/game",
                              links = new Dictionary<string, string> {
                                  { "windows", "https://github.com/smelt/game/releases/download/v1/game.exe" }
                              } };
        }
        static HttpResponseMessage Binary(HttpStatusCode status, byte[] b)
        {
            var r = new HttpResponseMessage(status) { Content = new ByteArrayContent(b) };
            r.Headers.ETag = new EntityTagHeaderValue("\"asset-1\"");
            r.Content.Headers.ContentDisposition =
                new ContentDispositionHeaderValue("attachment") { FileName = "game.exe" };
            return r;
        }
        static void Seed(string dir, Game g, long offset)
        {
            File.WriteAllBytes(Path.Combine(dir, "transfer.part"), data.Take((int)offset).ToArray());
            File.WriteAllText(
                Path.Combine(dir, "transfer.json"),
                new JavaScriptSerializer().Serialize(
                    new PartialFile { Version = g.version, Source = g.links["windows"], ETag = "\"asset-1\"",
                                      Resource = start.AbsoluteUri, Filename = "game.exe" }));
        }
        static async Task Transfers(string dir)
        {
            var g = Game();
            var progress = new Progress<TransferProgress>();
            var ct = CancellationToken.None;
            var invalid = new Game { id = "bad", github_repo = "different/game", links = g.links };
            Check(Launcher.ReleaseEndpoint(invalid) == null && Launcher.ReleaseEndpoint(g).Host == "api.github.com",
                  "digest bound to catalog repository");
            string official = new string('a', 64);
            using (
                var api = new HttpClient(new Transport(q => new HttpResponseMessage(HttpStatusCode.OK) {
                    Content = new StringContent(new JavaScriptSerializer().Serialize(new ReleaseInfo {
                        assets = new List<ReleaseFile> { new ReleaseFile { browser_download_url = g.links["windows"],
                                                                           digest = "sha256:" + official } }
                    }))
                }))) Check(await Launcher.ExpectedHash(api, g, ct) == official, "publisher release digest");
            using (var http = new HttpClient(new Transport(q => Binary(HttpStatusCode.OK, data))))
            {
                var r = await Transfer.Fetch(http, start, g, dir, null, progress, ct);
                Check(r.Bytes == data.Length && r.Hash == Transfer.Hash(r.Temp), "full download and local hash");
                try
                {
                    await Transfer.Fetch(http, start, g, dir, official, progress, ct);
                    throw new Exception("accepted invalid digest");
                }
                catch (InvalidDataException)
                {
                    Check(!File.Exists(r.Temp), "mismatch discards package");
                }
            }
            Seed(dir, g, 4);
            bool ranged = false;
            using (var http = new HttpClient(
                       new Transport(q =>
                                     {
                                         ranged = q.Headers.Range.Ranges.Single().From == 4 &&
                                                  q.Headers.IfRange.EntityTag.Tag == "\"asset-1\"";
                                         var r = Binary(HttpStatusCode.PartialContent, data.Skip(4).ToArray());
                                         r.Content.Headers.ContentRange =
                                             new ContentRangeHeaderValue(4, data.Length - 1, data.Length);
                                         return r;
                                     })))
            {
                var r = await Transfer.Fetch(http, start, g, dir, null, progress, ct);
                Check(ranged && File.ReadAllBytes(r.Temp).SequenceEqual(data),
                      "range and If-Range resume exact bytes");
            }
            Seed(dir, g, 4);
            using (var http = new HttpClient(new Transport(q => Binary(HttpStatusCode.OK, data))))
            {
                var r = await Transfer.Fetch(http, start, g, dir, null, progress, ct);
                Check(File.ReadAllBytes(r.Temp).SequenceEqual(data), "ignored range restarts safely");
            }
            Seed(dir, g, 4);
            int calls = 0;
            using (var http = new HttpClient(new Transport(
                       q => ++calls == 1 ? Binary(HttpStatusCode.RequestedRangeNotSatisfiable, new byte[0])
                                         : Binary(HttpStatusCode.OK, data))))
            {
                var r = await Transfer.Fetch(http, start, g, dir, null, progress, ct);
                Check(calls == 2 && r.Bytes == data.Length, "416 restarts without appending");
            }
            Seed(dir, g, 4);
            using (var cancel = new CancellationTokenSource()) using (
                var http = new HttpClient(new Transport(q => Binary(HttpStatusCode.OK, data))))
            {
                cancel.Cancel();
                try
                {
                    await Transfer.Fetch(http, start, g, dir, null, progress, cancel.Token);
                    throw new Exception("cancel ignored");
                }
                catch (OperationCanceledException)
                {
                    Check(File.Exists(Path.Combine(dir, "transfer.part")), "cancellation retains resumable partial");
                }
            }
            using (var http = new HttpClient(new Transport(q => new HttpResponseMessage(HttpStatusCode.Redirect) {
                       Headers = { Location = new Uri("http://untrusted.example/file") }
                   })))
            {
                try
                {
                    await Transfer.Fetch(http, start, g, dir, null, progress, ct);
                    throw new Exception("redirect accepted");
                }
                catch (IOException)
                {
                    Check(true, "HTTPS redirect policy");
                }
            }
        }
        static void Zip(string dir)
        {
            string zip = Path.Combine(dir, "vendor.zip"), outdir = Path.Combine(dir, "payload");
            Directory.CreateDirectory(outdir);
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) using (
                var w = new StreamWriter(z.CreateEntry("bin/game.exe").Open())) w.Write("fixture");
            Packages.Extract(zip, outdir);
            Check(File.ReadAllText(Path.Combine(outdir, "bin", "game.exe")) == "fixture",
                  "portable package extraction");
            using (var reader = new StreamReader(Launcher.ZoneStream(Path.Combine(outdir, "bin", "game.exe"), false)))
                Check(reader.ReadToEnd().Contains("ZoneId=3"), "Windows internet zone preserved");
            File.Delete(zip);
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) z.CreateEntry("../outside.exe");
            Reject(() => Packages.Extract(zip, outdir), "archive traversal rejected");
            Packages.RemoveTree(outdir);
            Check(!Directory.Exists(outdir), "managed uninstall");
        }
        static async Task Client(string root)
        {
            string device = new string('a', 64);
            Directory.CreateDirectory(root);
            File.WriteAllBytes(
                Path.Combine(root, "device.bin"),
                ProtectedData.Protect(Encoding.UTF8.GetBytes(device), null, DataProtectionScope.CurrentUser));
            var dl = Path.Combine(root, "Downloads", "test");
            Directory.CreateDirectory(dl);
            File.WriteAllText(Path.Combine(dl, "legacy.zip"), "legacy");
            File.WriteAllText(
                Path.Combine(root, "downloads.json"),
                "[{\"id\":\"test\",\"title\":\"Original\",\"version\":\"0.1\",\"filename\":\"legacy.zip\"}]");
            Uri opened = null;
            bool validPair = false, expired = false, bearer = false, pending = true, revoked = false;
            var json = new JavaScriptSerializer();
            var transport = new Transport(
                q =>
                {
                    string path = q.RequestUri.AbsolutePath, result;
                    if (path == "/api/games")
                    {
                        Check(q.Headers.Authorization == null, "public catalog without token");
                        result = json.Serialize(new Catalog { games = new List<Game> { Game() } });
                    }
                    else if (path == "/api/launcher/start")
                    {
                        Check(q.Method == HttpMethod.Post && q.Headers.Authorization == null,
                              "start pairing without credentials");
                        result = json.Serialize(new Pairing { token = validPair ? device : "invalid",
                                                              code = new string('b', 32),
                                                              url = "https://unrelated.example/" });
                    }
                    else if (path == "/api/launcher/library")
                    {
                        if (expired)
                            return new HttpResponseMessage(
                                HttpStatusCode.Unauthorized) { Content = new StringContent("{}") };
                        bearer = q.Headers.Authorization.Parameter == device;
                        result = json.Serialize(new Library {
                            pending = pending,
                            user = pending ? null : new User { username = "player", display_name = "Player" },
                            library = new List<Game> { Game() }, favorites = new List<Game> { Game() }
                        });
                    }
                    else if (path == "/api/launcher/disconnect")
                    {
                        revoked = q.Method == HttpMethod.Post && q.Headers.Authorization.Parameter == device;
                        result = "{}";
                    }
                    else
                        throw new InvalidOperationException(path);
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(result) };
                });
            using (var l = new Launcher(root, transport, false, u => opened = u))
            {
                l.Show();
                await Covers(Path.Combine(root,"cache-test"));
                Application.DoEvents();
                Check(Field<List<DownloadRecord>>(l, "records").Count == 1, "Alpha 0.1 state migration");
                await(Task) Call(l, "RefreshCatalog");
                await(Task) Call(l, "Sync", true);
                Check(Field<User>(l, "player") == null, "pending device");
                pending = false;
                await(Task) Call(l, "Sync", true);
                Check(bearer && Field<User>(l, "player").username == "player" &&
                          Field<List<Game>>(l, "favorites").Count == 1,
                      "DPAPI token and authorized collection sync");
                Call(l, "Switch", "library");
                Check(Field<Feature>(l, "hero").Card.Id == "test", "library card selection");
                Field<TextBox>(l, "search").Text = "unmatched";
                Check(Field<Feature>(l, "hero").Card == null, "filtered empty state");
                Field<TextBox>(l, "search").Clear();
                l.Size = new Size(800, 600);
                Application.DoEvents();
                using (var bitmap = new Bitmap(l.Width, l.Height)) l.DrawToBitmap(bitmap, l.ClientRectangle);
                Check(Field<CardGrid>(l, "grid").ClientSize.Width > 350, "compact library layout");
                Check(Launcher.VersionStatus(Game(), "0.1", "Baixado").Contains("Nova versão"),
                      "version change detection");
                await(Task) Call(l, "Disconnect");
                Check(revoked && !File.Exists(Path.Combine(root, "device.bin")) &&
                          Field<List<Game>>(l, "favorites").Count == 0,
                      "device revocation and local logout");
                await(Task) Call(l, "Pair");
                Check(opened == null && !File.Exists(Path.Combine(root, "device.bin")), "malformed pairing rejected");
                validPair = true;
                await(Task) Call(l, "Pair");
                Check(opened != null &&
                          opened.AbsoluteUri ==
                              "https://smelt.kg-digital-studio.workers.dev/launcher?code=" + new string('b', 32),
                      "browser pairing is restricted to official origin and code");
                Check(Encoding.UTF8.GetString(
                          ProtectedData.Unprotect(File.ReadAllBytes(Path.Combine(root, "device.bin")), null,
                                                  DataProtectionScope.CurrentUser)) == device,
                      "pair stores current-user DPAPI token");
                await(Task) Call(l, "Sync", true);
                expired = true;
                await(Task) Call(l, "Sync", true);
                Check(Field<User>(l, "player") == null && Field<List<Game>>(l, "library").Count == 0 &&
                          !File.Exists(Path.Combine(root, "device.bin")),
                      "revoked authorization clears private collection");
                var grid = Field<CardGrid>(l, "grid");
                var items =
                    Enumerable.Range(0, 10000)
                        .Select(n => new Card { Id = n.ToString(), Title = "Game " + n, Subtitle = "Windows" })
                        .ToList();
                grid.Bind(items, null);
                Check(grid.Controls.Count == 0 && grid.AutoScrollMinSize.Height > 100000,
                      "virtualized ten-thousand-card library");
                Check(Field<TextBox>(l, "search").Height > 10 && Field<Label>(l, "section").Height > 20,
                      "search and heading visible at compact size");
                var stage = Path.Combine(root, "Games", ".install-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(stage);
                var fixture = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FixtureGame.exe");
                var record = Field<List<DownloadRecord>>(l, "records").Single();
                // Link a locally compiled test program, never a downloaded game.
                string marker = Path.Combine(root, "started");
                Environment.SetEnvironmentVariable("SMELT_TEST_LAUNCH_MARKER", marker);
                Call(l, "PublishInstall", stage, record, fixture, true);
                Call(l, "LaunchInstalled");
                for (int i = 0; i < 100 && !File.Exists(marker); i++)
                    await Task.Delay(50);
                Check(File.Exists(marker), "explicit launch of linked local fixture");
                await (Task)Call(l, "RemoveInstallation", record.id);
                Check(File.Exists(fixture) && !Directory.Exists(Path.Combine(root, "Games", record.id)),
                      "removing external link preserves external files");
                Directory.CreateDirectory(Path.Combine(stage, "content"));
                File.WriteAllText(Path.Combine(stage, "content", "game.exe"), "package fixture");
                Call(l, "PublishInstall", stage, record, "game.exe", false);
                Field<Dictionary<string, Installation>>(l, "installations").Clear();
                Call(l, "LoadInstalls");
                Check(Field<Dictionary<string, Installation>>(l, "installations")[record.id].Version == "0.1",
                      "managed install survives reload");
                await (Task)Call(l, "RemoveInstallation", record.id);
                Check(!Directory.Exists(Path.Combine(root, "Games", record.id)),
                      "uninstall removes managed payload and manifest");
                Environment.SetEnvironmentVariable("SMELT_TEST_LAUNCH_MARKER", null);
                l.Close();
            }
        }
        static void Pump(Func<Task> work)
        {
            Exception failure = null;
            using (var context = new ApplicationContext())
            {
                EventHandler run = null;
                run = async delegate
                {
                    Application.Idle -= run;
                    try
                    {
                        await work();
                    }
                    catch (Exception ex)
                    {
                        failure = ex;
                    }
                    finally
                    {
                        context.ExitThread();
                    }
                };
                Application.Idle += run;
                Application.Run(context);
            }
            if (failure != null)
                throw new Exception("Windows client test", failure);
        }
        [STAThread]
        static int Main(string[] args)
        {
            var dir = Path.Combine(Path.GetTempPath(), "SMELT-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                System.Net.ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                Application.EnableVisualStyles();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                if (args.Contains("--public-smoke"))
                {
                    Pump(() => PublicSmoke(dir));
                    return 0;
                }
                Check(!Launcher.SafeFilename("CON.exe") && !Launcher.SafeFilename("..\\x.exe") &&
                          !Launcher.IsId("../x"),
                      "legacy file and ID validation");
                Transfers(dir).GetAwaiter().GetResult();
                ResumeWithoutETag(Path.Combine(dir,"with-date"),true).GetAwaiter().GetResult();
                ResumeWithoutETag(Path.Combine(dir,"with-digest"),false).GetAwaiter().GetResult();
                Zip(dir);
                Pump(() => Client(Path.Combine(dir, "user")));
                Console.WriteLine(count + " verified assertions");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
