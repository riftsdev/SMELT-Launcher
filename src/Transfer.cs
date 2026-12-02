using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SmeltLauncher
{
    sealed class PartialFile
    {
        public string Version, Source, Resource, ETag, Filename, Modified, OfficialHash;
    }
    sealed class Receipt
    {
        public string Temp, Name, Hash;
        public long Bytes;
    }
    sealed class TransferProgress
    {
        public long Received;
        public long? Total;
        public double Rate;
    }
    static class Transfer
    {
        internal const long MaxBytes = 2L * 1024 * 1024 * 1024;
        internal static bool Digest(string value)
        {
            return value != null && Regex.IsMatch(value, @"\A[0-9a-fA-F]{64}\z");
        }
        internal static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter
                .ToString(sha.ComputeHash(stream))
                .Replace("-", "")
                .ToLowerInvariant();
        }
        internal static void CheckHash(string expected, string actual)
        {
            if (expected != null &&
                (!Digest(expected) || !String.Equals(expected, actual, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("SHA-256 divergente ou inválido. O pacote foi rejeitado.");
        }
        internal static string Filename(HttpResponseMessage response, Uri url)
        {
            var cd = response.Content.Headers.ContentDisposition;
            string name = cd == null ? null : cd.FileNameStar ?? cd.FileName;
            if (String.IsNullOrWhiteSpace(name))
                name = Uri.UnescapeDataString(Path.GetFileName(url.AbsolutePath));
            name = (name ?? "").Trim('"');
            if (!Launcher.SafeFilename(name) ||
                !new[] { ".exe", ".msi", ".zip" }.Contains(Path.GetExtension(name).ToLowerInvariant()))
                throw new InvalidDataException("Formato não reconhecido. Use a página do jogo.");
            return name;
        }
        static bool StrongTag(string raw)
        {
            EntityTagHeaderValue tag;
            return EntityTagHeaderValue.TryParse(raw, out tag) && !tag.IsWeak && tag.Tag != "*";
        }
        static string ModifiedValidator(HttpResponseMessage response)
        {
            var modified = response.Content.Headers.LastModified;
            var date = response.Headers.Date;
            if (response.Headers.ETag != null || !modified.HasValue || !date.HasValue ||
                (date.Value - modified.Value).TotalSeconds < 60) return null;
            return modified.Value.ToString("R", CultureInfo.InvariantCulture);
        }
        internal static PartialFile LoadPartial(string metadata, string part, Game game, string expected)
        {
            if (!File.Exists(metadata) || !File.Exists(part))
                return null;
            try
            {
                var p = new JavaScriptSerializer().Deserialize<PartialFile>(File.ReadAllText(metadata));
                DateTimeOffset modified;
                long size = new FileInfo(part).Length;
                return p != null && size > 0 && size < MaxBytes && p.Version == game.version &&
                               p.Source == game.links["windows"] && Launcher.SafeFilename(p.Filename) &&
                               (StrongTag(p.ETag) || DateTimeOffset.TryParseExact(p.Modified, "R", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out modified) ||
                                (Digest(expected) && String.Equals(expected,p.OfficialHash,StringComparison.OrdinalIgnoreCase)))
                           ? p
                           : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
        static void Clear(string part, string meta)
        {
            File.Delete(meta);
            File.Delete(part);
        }
        static async Task<HttpResponseMessage> Request(HttpClient http, Uri start, PartialFile saved, long offset,
                                                       CancellationToken ct)
        {
            Uri url = start;
            for (int hop = 0; hop < 8; hop++)
            {
                if (url.Scheme != "https" || url.UserInfo.Length != 0 || url.IsLoopback)
                    throw new IOException("Redirecionamento inseguro.");
                using (var req = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    if (saved != null && saved.Resource == url.GetLeftPart(UriPartial.Path))
                    {
                        req.Headers.Range = new RangeHeaderValue(offset, null);
                        if (StrongTag(saved.ETag)) req.Headers.IfRange = new RangeConditionHeaderValue(EntityTagHeaderValue.Parse(saved.ETag));
                        else if (saved.Modified != null) req.Headers.IfRange = new RangeConditionHeaderValue(DateTimeOffset.ParseExact(saved.Modified,"R",CultureInfo.InvariantCulture));
                    }
                    var response =
                        await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                    try
                    {
                        int status = (int)response.StatusCode;
                        if (status < 300 || status >= 400)
                        {
                            response.RequestMessage = req;
                            return response;
                        }
                        if (response.Headers.Location == null)
                            throw new IOException("Redirecionamento inválido.");
                        url = new Uri(url, response.Headers.Location);
                    }
                    catch
                    {
                        response.Dispose();
                        throw;
                    }
                    response.Dispose();
                }
            }
            throw new IOException("Muitos redirecionamentos.");
        }
        static bool Matches(HttpResponseMessage r, PartialFile p, long offset, string expected)
        {
            var range = r.Content.Headers.ContentRange;
            return p != null && r.RequestMessage.RequestUri.GetLeftPart(UriPartial.Path) == p.Resource &&
                   (StrongTag(p.ETag) ? (r.Headers.ETag != null && r.Headers.ETag.ToString() == p.ETag)
                    : p.Modified != null ? ModifiedValidator(r) == p.Modified
                    : Digest(expected) && String.Equals(expected,p.OfficialHash,StringComparison.OrdinalIgnoreCase)) && range != null &&
                   range.Unit == "bytes" && range.From == offset && range.Length.HasValue && range.Length > offset &&
                   range.To == range.Length - 1 &&
                   (!r.Content.Headers.ContentLength.HasValue ||
                    r.Content.Headers.ContentLength == range.Length - offset);
        }
        internal static async Task<Receipt> Fetch(HttpClient http, Uri start, Game game, string dir, string expected,
                                                  IProgress<TransferProgress> progress, CancellationToken ct)
        {
            Directory.CreateDirectory(dir);
            string part = Path.Combine(dir, "transfer.part"), meta = Path.Combine(dir, "transfer.json");
            var saved = LoadPartial(meta, part, game, expected);
            if (saved == null)
                Clear(part, meta);
            long offset = saved == null ? 0 : new FileInfo(part).Length;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                using (var response = await Request(http, start, saved, offset, ct).ConfigureAwait(false))
                {
                    bool append =
                        response.StatusCode == HttpStatusCode.PartialContent && Matches(response, saved, offset, expected);
                    if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable ||
                        (response.StatusCode == HttpStatusCode.PartialContent && !append))
                    {
                        Clear(part, meta);
                        saved = null;
                        offset = 0;
                        continue;
                    }
                    response.EnsureSuccessStatusCode();
                    if (!append && response.StatusCode != HttpStatusCode.OK)
                        throw new IOException("Resposta de download incompleta.");
                    if (!append)
                    {
                        offset = 0;
                        Clear(part, meta);
                    }
                    var type = response.Content.Headers.ContentType;
                    if (type != null && (type.MediaType.IndexOf("html", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         type.MediaType.IndexOf("json", StringComparison.OrdinalIgnoreCase) >= 0))
                        throw new InvalidDataException("O link abre uma página. Consulte a página do jogo.");
                    var url = response.RequestMessage.RequestUri;
                    string name = append ? saved.Filename : Filename(response, url);
                    long? total = append ? response.Content.Headers.ContentRange.Length
                                         : response.Content.Headers.ContentLength;
                    if (total.HasValue && (total <= 0 || total > MaxBytes))
                    {
                        Clear(part, meta);
                        throw new IOException("Arquivo fora do limite de 2 GB.");
                    }
                    var tag=response.Headers.ETag;
                    var modified=ModifiedValidator(response);
                    bool strong=tag!=null && StrongTag(tag.ToString());
                    bool resumable=strong || modified!=null || Digest(expected);
                    if (resumable)
                    {
                        var state = new PartialFile { Source = game.links["windows"], Version = game.version,
                            Filename = name, ETag = strong?tag.ToString():null, Modified=modified, OfficialHash=expected,
                            Resource = url.GetLeftPart(UriPartial.Path) };
                        File.WriteAllText(meta, new JavaScriptSerializer().Serialize(state));
                    }
                    long received = offset, last = 0;
                    var clock = Stopwatch.StartNew();
                    byte[] buffer = new byte[65536];
                    try
                    {
                        var mode = append ? FileMode.Append : FileMode.Create;
                        using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (ct.Register(() => response.Dispose()))
                        using (var file = new FileStream(part, mode, FileAccess.Write, FileShare.None, 65536, true))
                        {
                            while (true)
                            {
                                int size = await stream.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false);
                                if (size == 0)
                                    break;
                                received += size;
                                if (received > MaxBytes || (total.HasValue && received > total))
                                {
                                    resumable = false;
                                    throw new InvalidDataException("Tamanho inesperado.");
                                }
                                await file.WriteAsync(buffer, 0, size, ct).ConfigureAwait(false);
                                if (clock.ElapsedMilliseconds - last >= 250)
                                {
                                    last = clock.ElapsedMilliseconds;
                                    progress.Report(new TransferProgress { Received = received, Total = total,
                                                                           Rate = (received - offset) /
                                                                                  clock.Elapsed.TotalSeconds });
                                }
                            }
                        }
                        ct.ThrowIfCancellationRequested();
                        if (received == 0 || (total.HasValue && received != total))
                            throw new IOException("Download interrompido.");
                        string hash = await Task.Run(() => Hash(part), ct).ConfigureAwait(false);
                        resumable = false;
                        CheckHash(expected, hash);
                        ct.ThrowIfCancellationRequested();
                        File.Delete(meta);
                        return new Receipt { Temp = part, Name = name, Bytes = received, Hash = hash };
                    }
                    catch
                    {
                        if (!resumable)
                            Clear(part, meta);
                        ct.ThrowIfCancellationRequested();
                        throw;
                    }
                }
            }
            throw new IOException("O servidor não confirmou o intervalo solicitado.");
        }
    }
}
