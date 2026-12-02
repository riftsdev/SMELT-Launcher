using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SmeltLauncher
{
    static partial class Checks
    {
        // Explicit manual workflow only. Uses the same client and transfer engine as the UI.
        static async Task PublicSmoke(string root)
        {
            const string origin = "https://smelt.kg-digital-studio.workers.dev";
            using (var l = new Launcher(root, new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false },
                                        false))
            {
                l.Show();
                await(Task) Call(l, "RefreshCatalog");
                var games = Field<System.Collections.Generic.List<Game>>(l, "catalog");
                Check(games.Count > 0, "live public catalog: " + games.Count + " games");
                var artGame = games.FirstOrDefault(g => !String.IsNullOrEmpty(g.cover));
                if (artGame != null)
                {
                    var cache = Field<CoverCache>(l, "art");
                    for (int i = 0; i < 100 && cache.Get(artGame.cover) == null; i++)
                        await Task.Delay(150);
                    Check(cache.Get(artGame.cover) != null, "live cover decoded: " + artGame.title);
                }
                using (var shot = new Bitmap(l.Width, l.Height))
                {
                    l.DrawToBitmap(shot, new Rectangle(Point.Empty, l.Size));
                    shot.Save("catalogo-windows.png", ImageFormat.Png);
                }
                var game = games.FirstOrDefault(g => g.Has("windows"));
                if (game == null)
                    throw new Exception("No Windows package available for public validation.");
                using (var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5))) using (
                    var http = new HttpClient(
                        new HttpClientHandler { AllowAutoRedirect = false,
                                                UseCookies = false }) { Timeout = Timeout.InfiniteTimeSpan })
                {
                    string digest = await Launcher.ExpectedHash(Field<HttpClient>(l, "api"), game, timeout.Token);
                    var r = await Transfer.Fetch(
                        http, new Uri(origin + "/download/" + Uri.EscapeDataString(game.id) + "/windows"), game,
                        Path.Combine(root, "public-download"), digest, new Progress<TransferProgress>(),
                        timeout.Token);
                    Check(r.Bytes > 0, "live download " + r.Name + " · " + r.Bytes + " bytes · SHA-256 " + r.Hash);
                    if (digest != null)
                        Check(digest == r.Hash, "live official digest matched");
                }
                l.Close();
            }
        }
    }
}
