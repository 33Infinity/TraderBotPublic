using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace ServiceManager {
    public static class ServiceManager {
        private const string DATA_MANAGER_FILE_PATH = "C:\\Projects\\Crypto\\TraderBot\\DataManager\\bin\\Release\\netcoreapp3.1\\DataManager.exe";
        private const string WEB_SOCKET_CLIENT_FILE_PATH = "C:\\Projects\\Crypto\\Websockets\\WebsocketClient\\bin\\Release\\net6.0\\WebsocketClient.exe";
        private const string BOT_FILE_PATH = "C:\\Projects\\Crypto\\TraderBot\\TraderBot\\bin\\Release\\netcoreapp3.1\\Trader.exe";
        static void Main() {
            var task1 = Task.Run(() => Proc(DATA_MANAGER_FILE_PATH));
            var task2 = Task.Run(() => Proc(WEB_SOCKET_CLIENT_FILE_PATH));
            var task3 = Task.Run(() => Proc(BOT_FILE_PATH));
            Task.WaitAll(task1, task2, task3);
        }

        private static void Proc(string aPath) {
            while (true) {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.CreateNoWindow = false;
                startInfo.UseShellExecute = false;
                startInfo.FileName = aPath;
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