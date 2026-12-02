using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SmeltLauncher
{
    // All access to the bitmap set happens on the UI thread. Only one decode is in flight.
    sealed class CoverCache : IDisposable
    {
        readonly string directory;
        readonly HttpClient http;
        readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>();
        readonly LinkedList<string> order = new LinkedList<string>();
        readonly Dictionary<string, DateTime> failures = new Dictionary<string, DateTime>();
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        public event Action Changed;
        int visibleCards;
        bool economy, busy, disposed;
        public bool Economy
        {
            get { return economy; }
            set { economy = value; Trim(); }
        }
        public CoverCache(string directory, HttpMessageHandler transport = null)
        {
            this.directory = directory;
            http = new HttpClient(transport ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            {
                Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 8 * 1024 * 1024
            };
        }
        public void SetViewport(int cards)
        {
            visibleCards = cards;
            Trim();
        }
        int Capacity { get { return Economy ? 3 : Math.Max(12, visibleCards + 2); } }
        void Trim()
        {
            while (order.Count > Capacity)
            {
                string oldest = order.First.Value;
                order.RemoveFirst();
                images[oldest].Dispose();
                images.Remove(oldest);
            }
        }
        static Bitmap Fit(Image image, int width)
        {
            double scale = Math.Min(1, Math.Min((double)width / image.Width, (width * 0.69) / image.Height));
            var result = new Bitmap(Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
            try
            {
                using (var g=Graphics.FromImage(result))
                {
                    g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    g.DrawImage(image,new Rectangle(Point.Empty,result.Size));
                }
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        public Image Get(string address)
        {
            if (disposed || String.IsNullOrEmpty(address))
                return null;
            Bitmap image;
            if (images.TryGetValue(address, out image))
            {
                order.Remove(address);
                order.AddLast(address);
                return image;
            }
            Uri uri;
            DateTime retry;
            if (busy || !Uri.TryCreate(address, UriKind.Absolute, out uri) || uri.Scheme != "https" ||
                uri.IsLoopback || uri.UserInfo.Length != 0 ||
                (failures.TryGetValue(address, out retry) && retry > DateTime.UtcNow))
                return null;
            Fetch(address, uri);
            return null;
        }

        async void Fetch(string key, Uri uri)
        {
            busy = true;
            // Keep total decoded pixels bounded as the number of visible cards grows.
            int width = Math.Min(700, (int)Math.Sqrt(6000000.0 / (Capacity * 0.69)));
            try
            {
                Bitmap bitmap = await Task.Run(async delegate {
                    Directory.CreateDirectory(directory);
                    string path;
                    using (var sha = SHA256.Create()) path = Path.Combine(
                        directory,
                        BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "") +
                            ".jpg");
                    if (File.Exists(path) && File.GetLastWriteTimeUtc(path) > DateTime.UtcNow.AddDays(-7))
                    {
                        try
                        {
                            using (var cached = new Bitmap(path)) return Fit(cached, width);
                        }
                        catch (ArgumentException)
                        {
                            File.Delete(path);
                        }
                    }
                    using (var response = await http.GetAsync(uri, stop.Token).ConfigureAwait(false))
                    {
                        response.EnsureSuccessStatusCode();
                        using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (
                            var source = Image.FromStream(stream))
                        {
                            if ((long)source.Width * source.Height > 16000000)
                                throw new IOException("Capa muito grande.");
                            var thumb = Fit(source,width);
                            try
                            {
                                if (response.Headers.CacheControl == null || !response.Headers.CacheControl.NoStore)
                                {
                                    thumb.Save(path, ImageFormat.Jpeg);
                                    foreach (var f in new DirectoryInfo(directory)
                                                 .GetFiles("*.jpg")
                                                 .OrderByDescending(x => x.LastWriteTimeUtc)
                                                 .Skip(60))
                                        f.Delete();
                                }
                                return thumb;
                            }
                            catch
                            {
                                thumb.Dispose();
                                throw;
                            }
                        }
                    }
                });
                if (disposed)
                {
                    bitmap.Dispose();
                    return;
                }
                images[key] = bitmap;
                order.AddLast(key);
                Trim();
            }
            catch (Exception)
            {
                if (failures.Count >= 256)
                    failures.Clear();
                failures[key] = DateTime.UtcNow.AddMinutes(5);
            }
            finally
            {
                busy = false;
                if (!disposed && Changed != null)
                    Changed();
            }
        }

        public void Dispose()
        {
            disposed = true;
            stop.Cancel();
            http.Dispose();
            foreach (var bmp in images.Values)
                bmp.Dispose();
            images.Clear();
            stop.Dispose();
        }
    }
}
