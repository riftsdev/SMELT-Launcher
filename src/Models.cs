using System;
using System.Collections.Generic;

[assembly:System.Reflection.AssemblyTitle("SMELT Launcher")]
[assembly:System.Reflection.AssemblyProduct("SMELT Launcher")]
[assembly:System.Reflection.AssemblyCompany("SMELT")]
[assembly:System.Reflection.AssemblyVersion("0.2.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("0.2.0.0")]
namespace SmeltLauncher
{
    public sealed class Game
    {
        public string id { get; set; }
        public string title { get; set; }
        public string genre { get; set; }
        public string description { get; set; }
        public string version { get; set; }
        public Dictionary<string, string> links { get; set; }
        public string cover { get; set; }
        public string github_repo { get; set; }
        public Dictionary<string, string> sha256 { get; set; }
        public bool Has(string p)
        {
            return links != null && links.ContainsKey(p) && !String.IsNullOrWhiteSpace(links[p]);
        }
    }
    public sealed class Catalog
    {
        public List<Game> games { get; set; }
    }
    public sealed class User
    {
        public string username { get; set; }
        public string display_name { get; set; }
    }
    public sealed class Library
    {
        public bool pending { get; set; }
        public User user { get; set; }
        public List<Game> library { get; set; }
        public List<Game> favorites { get; set; }
    }
    public sealed class Pairing
    {
        public string token { get; set; }
        public string code { get; set; }
        public string url { get; set; }
    }
    public sealed class DownloadRecord
    {
        public string id { get; set; }
        public string title { get; set; }
        public string version { get; set; }
        public string filename { get; set; }
        public long bytes { get; set; }
        public string sha256 { get; set; }
        public string date { get; set; }
        public string officialHash { get; set; }
    }
}
