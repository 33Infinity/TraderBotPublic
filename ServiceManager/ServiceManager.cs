using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace ServiceManager {
    /// <summary>
    /// Keeps the data collector and the bot running, restarting each when it exits.
    /// Build them first: dotnet build -c Release TraderBot/Trader.sln
    /// </summary>
    public static class ServiceManager {
        private const string BUILD_OUTPUT = "bin/Release/net8.0";

        static void Main() {
            var root = FindRepositoryRoot();
            var dataManagerPath = Path.Combine(root, "DataManager", BUILD_OUTPUT, "DataManager.dll");
            var botPath = Path.Combine(root, "TraderBot", BUILD_OUTPUT, "Trader.dll");
            var task1 = Task.Run(() => Proc(dataManagerPath));
            var task3 = Task.Run(() => Proc(botPath));
            Task.WaitAll(task1, task3);
        }

        private static string FindRepositoryRoot() {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent) {
                if (File.Exists(Path.Combine(dir.FullName, "TraderBot", "Trader.sln"))) return dir.FullName;
            }
            throw new DirectoryNotFoundException("Could not find the repository root (TraderBot/Trader.sln) above " + AppContext.BaseDirectory);
        }

        private static void Proc(string anAssemblyPath) {
            while (true) {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.CreateNoWindow = false;
                startInfo.UseShellExecute = false;
                startInfo.FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
                startInfo.ArgumentList.Add(anAssemblyPath);
                startInfo.WindowStyle = ProcessWindowStyle.Minimized;
                try {
                    using (Process exeProcess = Process.Start(startInfo)) {
                        exeProcess.WaitForExit();
                    }
                }
                catch (Exception ex) {
                    Console.WriteLine(ex.Message);
                }
            }
        }
    }
}