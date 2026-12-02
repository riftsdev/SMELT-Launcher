using System;
using System.IO;

static class FixtureGame
{
    static void Main()
    {
        string marker = Environment.GetEnvironmentVariable("SMELT_TEST_LAUNCH_MARKER");
        if (!String.IsNullOrEmpty(marker))
            File.WriteAllText(marker, "started");
    }
}
