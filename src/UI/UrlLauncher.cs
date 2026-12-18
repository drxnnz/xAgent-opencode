using System;
using System.Diagnostics;
using XAgent.Core;

namespace XAgent.UI
{
    /// <summary>Opens a URL with the platform's default browser.</summary>
    public static class UrlLauncher
    {
        public static bool Open(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            try
            {
                if (AppPaths.IsWindows)
                {
                    Process.Start(url);
                    return true;
                }

                try
                {
                    Process.Start("xdg-open", url);
                    return true;
                }
                catch
                {
                    Process.Start("open", url);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
