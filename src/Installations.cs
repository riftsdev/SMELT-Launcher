using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SmeltLauncher
{
    sealed class Installation
    {
        public string Title, Version, Executable;
        public bool External;
    }
    static class Packages
    {
        internal static string Child(string root, string relative)
        {
            if (String.IsNullOrEmpty(relative) || Path.IsPathRooted(relative))
                throw new InvalidDataException("Caminho inválido no pacote.");
            var parts = relative.Replace('\\', '/').Split('/');
            if (parts.Any(p => !Launcher.SafeFilename(p) || p.Contains(":")))
                throw new InvalidDataException("Nome inválido no pacote.");
            return Path.Combine(root, String.Join(Path.DirectorySeparatorChar.ToString(), parts));
        }
        internal static void Extract(string archive, string target)
        {
            long bytes = 0;
            byte[] buffer = new byte[65536];
            using (var zip = ZipFile.OpenRead(archive))
            {
                if (zip.Entries.Count > 12000)
                    throw new InvalidDataException("O pacote excede 12.000 entradas.");
                foreach (var item in zip.Entries)
                {
                    bool folder = item.FullName.EndsWith("/") || item.FullName.EndsWith("\\");
                    string path =
                        Child(target, folder ? item.FullName.Substring(0, item.FullName.Length - 1) : item.FullName);
                    if (folder)
                    {
                        Directory.CreateDirectory(path);
                        continue;
                    }
                    if (item.Length > Transfer.MaxBytes - bytes)
                        throw new InvalidDataException("O pacote expandido excede 2 GB.");
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (var input = item.Open()) using (
                        var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        int n;
                        while ((n = input.Read(buffer, 0, buffer.Length)) != 0)
                        {
                            bytes += n;
                            if (bytes > Transfer.MaxBytes)
                                throw new InvalidDataException("Limite de extração atingido.");
                            output.Write(buffer, 0, n);
                        }
                    }
                    Launcher.MarkInternet(path);
                }
            }
        }
        internal static void RemoveTree(string dir)
        {
            var tree = new DirectoryInfo(dir);
            if ((tree.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                foreach (var file in tree.GetFiles())
                    file.Delete();
                foreach (var child in tree.GetDirectories())
                    RemoveTree(child.FullName);
            }
            tree.Delete();
        }
        internal static bool LocalExe(string path)
        {
            return !String.IsNullOrEmpty(path) && path.Length > 3 && Char.IsLetter(path[0]) && path[1] == ':' &&
                   path[2] == '\\' && Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
                   File.Exists(path);
        }
    }
    sealed partial class Launcher
    {
        string GameRoot
        {
            get {
                return Path.Combine(root, "Games");
            }
        }
        string InstallDir(string id)
        {
            if (!IsId(id))
                throw new IOException("ID inválido.");
            return Path.Combine(GameRoot, id);
        }
        void LoadInstalls()
        {
            Directory.CreateDirectory(GameRoot);
            foreach (string dir in Directory.GetDirectories(GameRoot))
            {
                string id = Path.GetFileName(dir);
                // An interrupted publish or uninstall can leave a private staging directory.
                if (System.Text.RegularExpressions.Regex.IsMatch(id, @"\A\.(install|remove)-[0-9a-f]{32}\z"))
                {
                    try
                    {
                        Packages.RemoveTree(dir);
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                    continue;
                }
                if (!IsId(id))
                    continue;
                try
                {
                    string manifest = Path.Combine(dir, "installation.json");
                    if (!File.Exists(manifest))
                        continue;
                    var item = json.Deserialize<Installation>(File.ReadAllText(manifest));
                    if (item == null || String.IsNullOrWhiteSpace(item.Executable))
                        continue;
                    if (!item.External)
                        Packages.Child(Path.Combine(dir, "content"), item.Executable);
                    installations[id] = item;
                }
                catch (IOException)
                {
                }
                catch (InvalidDataException) {}
                catch (ArgumentException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }
        }
        static string ChooseExe(string start, string title)
        {
            using (var dialog = new OpenFileDialog { Title = title, Filter = "Aplicativos Windows (*.exe)|*.exe",
                                                     InitialDirectory = start, CheckFileExists = true,
                                                     Multiselect = false }) return dialog.ShowDialog() ==
                    DialogResult.OK
                ? dialog.FileName
                : null;
        }
        void PublishInstall(string stage, DownloadRecord r, string exe, bool external)
        {
            var item =
                new Installation { Title = r.title, Version = r.version, Executable = exe, External = external };
            File.WriteAllText(Path.Combine(stage, "installation.json"), json.Serialize(item));
            Directory.Move(stage, InstallDir(r.id));
            installations[r.id] = item;
            Switch("installed");
        }
        void LinkExisting(DownloadRecord r)
        {
            string exe = ChooseExe(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                   "Selecione o executável do jogo instalado");
            if (!Packages.LocalExe(exe))
                return;
            string stage = Path.Combine(GameRoot, ".install-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                PublishInstall(stage, r, exe, true);
                SetStatus("Jogo vinculado a " + exe);
            }
            finally
            {
                if (Directory.Exists(stage))
                    Packages.RemoveTree(stage);
            }
        }
        async Task Install()
        {
            var r = local;
            if (r == null || installing || installations.ContainsKey(r.id))
                return;
            string ext = Path.GetExtension(r.filename).ToLowerInvariant();
            if (ext != ".exe" && ext != ".msi" && ext != ".zip")
            {
                SetStatus("Tipo de pacote não suportado.");
                return;
            }
            bool portable = ext == ".zip";
            if (ext == ".exe")
            {
                var mode =
                    MessageBox.Show("Este EXE é um jogo portátil?\n\nSim — copiar como jogo portátil.\nNão — abrir " +
                                    "como instalador do desenvolvedor.\nCancelar — voltar.",
                                    "Formato de " + r.title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (mode == DialogResult.Cancel)
                    return;
                portable = mode == DialogResult.Yes;
            }
            string prompt =
                (portable ? "Instalar na pasta de jogos SMELT" : "Abrir o instalador do desenvolvedor") + "?\n\n" +
                r.title + "\n" + RecordPath(r) + "\n\n" +
                (String.IsNullOrEmpty(r.officialHash) ? "Sem SHA-256 oficial. Confira a origem antes de continuar."
                                                      : "O SHA-256 será comparado ao valor oficial.");
            if (MessageBox.Show(prompt, "Autorizar instalação", MessageBoxButtons.OKCancel,
                                MessageBoxIcon.Question) != DialogResult.OK)
                return;
            string stage = null;
            installing = true;
            UpdateButtons();
            try
            {
                string path = RecordPath(r);
                SetStatus("Verificando o pacote…");
                using (var guard = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    string digest = await Task.Run(() => Transfer.Hash(path));
                    if (!Transfer.Digest(r.sha256))
                        throw new IOException("Registro de integridade indisponível. Baixe novamente.");
                    Transfer.CheckHash(r.sha256, digest);
                    string official = r.officialHash;
                    if (official == null)
                    {
                        var current =
                            catalog.FirstOrDefault(g => g.id == r.id && g.version == r.version && g.Has("windows"));
                        if (current != null)
                            official = await ExpectedHash(api, current, System.Threading.CancellationToken.None);
                    }
                    Transfer.CheckHash(official, digest);
                    if (!portable)
                    {
                        using (var process = Process.Start(new ProcessStartInfo(
                                   path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path) }))
                        {
                            if (process != null)
                            {
                                SetStatus("Instalador aberto. Conclua a instalação no Windows.");
                                await Task.Run(() => process.WaitForExit());
                                if (process.ExitCode != 0)
                                {
                                    SetStatus("Instalador encerrado com código " + process.ExitCode +
                                              ". Se o jogo estiver instalado, use Vincular executável.");
                                    return;
                                }
                            }
                        }
                        LinkExisting(r);
                        return;
                    }
                    stage = Path.Combine(GameRoot, ".install-" + Guid.NewGuid().ToString("N"));
                    string content = Path.Combine(stage, "content");
                    Directory.CreateDirectory(content);
                    string exe = r.filename;
                    if (ext == ".zip")
                    {
                        SetStatus("Extraindo " + r.title + "…");
                        await Task.Run(() => Packages.Extract(path, content));
                        var programs = Directory.GetFiles(content, "*.exe", SearchOption.AllDirectories);
                        if (programs.Length == 0)
                            throw new IOException("O ZIP não contém um executável de jogo.");
                        string chosen = programs.Length == 1
                                            ? programs[0]
                                            : ChooseExe(content, "Escolha o executável do jogo neste pacote");
                        if (chosen == null)
                            return;
                        if (!programs.Contains(chosen, StringComparer.OrdinalIgnoreCase))
                            throw new IOException("Escolha um executável do pacote.");
                        exe = chosen.Substring(content.Length + 1);
                    }
                    else
                    {
                        string dest = Path.Combine(content, exe);
                        await Task.Run(() =>
                                       {
                                           File.Copy(path, dest);
                                           MarkInternet(dest);
                                       });
                    }
                    PublishInstall(stage, r, exe, false);
                    SetStatus("Instalação concluída. Selecione Jogar para iniciar.");
                }
            }
            catch (Exception ex)
            {
                SetStatus("Instalação: " + ex.Message);
            }
            finally
            {
                try
                {
                    if (stage != null && Directory.Exists(stage))
                        Packages.RemoveTree(stage);
                }
                catch (IOException ex)
                {
                    SetStatus(ex.Message);
                }
                installing = false;
                UpdateButtons();
            }
        }
        void LaunchInstalled()
        {
            if (installedId == null)
                return;
            try
            {
                var item = installations[installedId];
                string exe = item.External
                                 ? item.Executable
                                 : Packages.Child(Path.Combine(InstallDir(installedId), "content"), item.Executable);
                if (!Packages.LocalExe(exe))
                    throw new IOException("Executável indisponível. Confira a instalação.");
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true,
                                                          WorkingDirectory = Path.GetDirectoryName(exe) });
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message);
            }
        }
        async Task RemoveInstallation(string id)
        {
            string trash = Path.Combine(GameRoot, ".remove-" + Guid.NewGuid().ToString("N"));
            Directory.Move(InstallDir(id), trash);
            installations.Remove(id);
            RenderList();
            await Task.Run(() => Packages.RemoveTree(trash));
        }
        async Task Uninstall()
        {
            string id = installedId;
            if (id == null)
                return;
            var item = installations[id];
            try
            {
                if (item.External && Packages.LocalExe(item.Executable))
                {
                    if (MessageBox.Show(
                            "Este jogo tem instalador próprio. Abrir Aplicativos do Windows para desinstalar " +
                                item.Title + "?",
                            "Desinstalar", MessageBoxButtons.YesNo) != DialogResult.Yes)
                        return;
                    Process.Start(new ProcessStartInfo("ms-settings:appsfeatures") { UseShellExecute = true });
                    SetStatus("Após desinstalar, use Desinstalar novamente para remover o vínculo.");
                    return;
                }
                if (MessageBox.Show((item.External ? "Remover o vínculo com "
                                                   : "Remover a pasta gerenciada e todos os arquivos de ") +
                                        item.Title + "?",
                                    "Desinstalar", MessageBoxButtons.YesNo) != DialogResult.Yes)
                    return;
                await RemoveInstallation(id);
                SetStatus("Jogo removido da biblioteca de instalados.");
            }
            catch (Exception ex)
            {
                SetStatus("Desinstalação: " + ex.Message);
            }
        }
    }
}
