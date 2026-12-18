using System;
using Avalonia;

namespace SimpleSticky
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (!SingleInstance.TryAcquire())
            {
                // 已有实例在运行：让它新建一张便签后自己退出。
                SingleInstance.SendNewNote();
                return;
            }

            AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .LogToTrace()
                .StartWithClassicDesktopLifetime(args);
        }
    }
}
