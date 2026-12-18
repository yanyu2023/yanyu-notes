using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace SimpleSticky
{
    /// <summary>
    /// 单实例控制：第一个实例持有锁文件并监听本地 Unix 套接字；
    /// 再次运行程序时连接该套接字，请求「新建一张便签」（等价于 Windows 版的
    /// FindWindow + PostMessage(WM_APP_NEW_NOTE)）。
    /// </summary>
    internal static class SingleInstance
    {
        private const string LockFileName = "yanyu-notes.lock";
        private const string SocketFileName = "yanyu-notes.sock";

        private static FileStream lockStream;
        private static Socket listener;
        private static Thread acceptThread;

        private static string RuntimeDir()
        {
            string dir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                dir = Path.GetTempPath();
            }
            return dir;
        }

        internal static string LockPath()
        {
            return Path.Combine(RuntimeDir(), LockFileName);
        }

        internal static string SocketPath()
        {
            return Path.Combine(RuntimeDir(), SocketFileName);
        }

        internal static bool TryAcquire()
        {
            try
            {
                lockStream = new FileStream(LockPath(), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static void StartServer(Action onNewNote)
        {
            string path = SocketPath();
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }

            try
            {
                listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                listener.Bind(new UnixDomainSocketEndPoint(path));
                listener.Listen(8);
            }
            catch
            {
                listener = null;
                return;
            }

            acceptThread = new Thread(() =>
            {
                while (true)
                {
                    Socket client = null;
                    try
                    {
                        client = listener.Accept();
                        byte[] buffer = new byte[64];
                        int read = client.Receive(buffer);
                        string message = read > 0 ? Encoding.UTF8.GetString(buffer, 0, read) : "";
                        if (message.StartsWith("new", StringComparison.OrdinalIgnoreCase))
                        {
                            onNewNote();
                        }
                    }
                    catch
                    {
                        return;
                    }
                    finally
                    {
                        try
                        {
                            client?.Close();
                        }
                        catch
                        {
                        }
                    }
                }
            });
            acceptThread.IsBackground = true;
            acceptThread.Start();
        }

        /// <summary>第二个实例调用：通知已有实例新建一张便签，然后自己退出。</summary>
        internal static void SendNewNote()
        {
            string path = SocketPath();
            for (int i = 0; i < 40; i++)
            {
                try
                {
                    using (Socket client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
                    {
                        client.Connect(new UnixDomainSocketEndPoint(path));
                        client.Send(Encoding.UTF8.GetBytes("new\n"));
                        client.Shutdown(SocketShutdown.Both);
                    }
                    return;
                }
                catch
                {
                    Thread.Sleep(50);
                }
            }
        }

        internal static void Release()
        {
            try
            {
                listener?.Close();
            }
            catch
            {
            }
            try
            {
                if (File.Exists(SocketPath()))
                {
                    File.Delete(SocketPath());
                }
            }
            catch
            {
            }
            try
            {
                lockStream?.Dispose();
                lockStream = null;
            }
            catch
            {
            }
        }
    }
}
