using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace SimpleSticky
{
    internal static class Dialogs
    {
        internal static Task<bool> Confirm(Window owner, string message, string title)
        {
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();

            TextBlock text = new TextBlock
            {
                Text = message,
                FontFamily = NoteWindow.UiFont,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 18)
            };

            Button yes = new Button
            {
                Content = "是",
                Width = 84,
                Height = 32,
                IsDefault = true,
                FontFamily = NoteWindow.UiFont
            };

            Button no = new Button
            {
                Content = "否",
                Width = 84,
                Height = 32,
                IsCancel = true,
                FontFamily = NoteWindow.UiFont
            };

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 10
            };
            buttons.Children.Add(no);
            buttons.Children.Add(yes);

            StackPanel panel = new StackPanel
            {
                Margin = new Thickness(22, 20, 22, 18)
            };
            panel.Children.Add(text);
            panel.Children.Add(buttons);

            Window dialog = new Window
            {
                Title = title,
                Width = 340,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = panel,
                Icon = NoteApp.AppIcon
            };

            bool decided = false;

            System.Action accept = () =>
            {
                if (decided)
                {
                    return;
                }
                decided = true;
                tcs.TrySetResult(true);
                dialog.Close();
            };

            System.Action reject = () =>
            {
                if (decided)
                {
                    return;
                }
                decided = true;
                tcs.TrySetResult(false);
                dialog.Close();
            };

            yes.Click += delegate { accept(); };
            no.Click += delegate { reject(); };

            dialog.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    accept();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    reject();
                    e.Handled = true;
                }
            };

            dialog.Opened += delegate { yes.Focus(); };

            dialog.Closing += delegate
            {
                if (!decided)
                {
                    decided = true;
                    tcs.TrySetResult(false);
                }
            };

            if (owner != null && owner.IsVisible)
            {
                dialog.ShowDialog(owner);
            }
            else
            {
                dialog.Show();
            }

            return tcs.Task;
        }
    }
}
