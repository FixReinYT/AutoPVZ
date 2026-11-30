using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AutoPVZ.Server;

public sealed class ServerWindow : Window
{
    private readonly ServerHost _host = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _localAddress = new();
    private readonly TextBlock _lanAddress = new();
    private readonly TextBlock _keyText = new();
    private readonly Button _start = new() { Content = "Запустить сервер" };
    private readonly Button _stop = new() { Content = "Остановить сервер", IsEnabled = false };

    public ServerWindow()
    {
        Title = "AutoPVZ Server";
        Width = 760;
        Height = 560;
        MinWidth = 650;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush("#F2F4F8");
        Content = BuildUi();

        _start.Click += async (_, _) => await StartServerAsync();
        _stop.Click += async (_, _) => await StopServerAsync();
        Loaded += async (_, _) => await StartServerAsync();
        Closed += async (_, _) => await _host.DisposeAsync();
    }

    private UIElement BuildUi()
    {
        var root = new StackPanel { Margin = new Thickness(24) };
        var header = new Border { Background = Brush("#172238"), CornerRadius = new CornerRadius(12), Padding = new Thickness(22) };
        header.Child = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = "AutoPVZ Server", FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Brushes.White },
                new TextBlock { Text = "Отдельный локальный сервер для Admin и Terminal", Margin = new Thickness(0, 5, 0, 0), Foreground = Brush("#C8D2E5") }
            }
        };
        root.Children.Add(header);

        var panel = new Border
        {
            Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(22),
            Margin = new Thickness(0, 18, 0, 0), BorderBrush = Brush("#E0E5EE"), BorderThickness = new Thickness(1)
        };
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = "Состояние сервера", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Brush("#172238") });
        _status.Text = "Запуск...";
        _status.FontSize = 16;
        _status.Margin = new Thickness(0, 10, 0, 18);
        content.Children.Add(_status);
        content.Children.Add(Label("На этом компьютере"));
        _localAddress.Text = "http://127.0.0.1:5080";
        content.Children.Add(Value(_localAddress));
        content.Children.Add(Label("Для других компьютеров в локальной сети"));
        _lanAddress.Text = "Определяется...";
        content.Children.Add(Value(_lanAddress));
        content.Children.Add(Label("Ключ подключения"));
        _keyText.Text = _host.PairingKey;
        content.Children.Add(Value(_keyText));

        var copyRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 14) };
        var copyKey = Button("Копировать ключ");
        copyKey.Click += (_, _) => Copy(_host.PairingKey);
        var copyLocal = Button("Копировать локальный адрес");
        copyLocal.Margin = new Thickness(8, 0, 0, 0);
        copyLocal.Click += (_, _) => Copy("http://127.0.0.1:5080");
        copyRow.Children.Add(copyKey);
        copyRow.Children.Add(copyLocal);
        content.Children.Add(copyRow);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        _start.Background = Brush("#2858D8");
        _start.Foreground = Brushes.White;
        _start.Padding = new Thickness(16, 10, 16, 10);
        _stop.Padding = new Thickness(16, 10, 16, 10);
        _stop.Margin = new Thickness(8, 0, 0, 0);
        buttons.Children.Add(_start);
        buttons.Children.Add(_stop);
        content.Children.Add(buttons);

        content.Children.Add(new TextBlock
        {
            Text = "Порядок запуска: 1) Server на компьютере сотрудника. 2) Admin и Terminal на этом или другом компьютере. Для другого ПК используй LAN-адрес. Разреши доступ в Windows Firewall только для частной сети.",
            TextWrapping = TextWrapping.Wrap, Foreground = Brush("#596579"), Margin = new Thickness(0, 18, 0, 0)
        });
        content.Children.Add(new TextBlock
        {
            Text = "Это тестовый локальный сервер. Не открывай порт 5080 в интернет и не используй для реальных платежей или персональных данных.",
            TextWrapping = TextWrapping.Wrap, Foreground = Brush("#9A4B22"), Margin = new Thickness(0, 10, 0, 0)
        });
        panel.Child = content;
        root.Children.Add(panel);
        return root;
    }

    private async Task StartServerAsync()
    {
        _start.IsEnabled = false;
        _status.Text = "Запуск сервера...";
        try
        {
            await _host.StartAsync();
            _status.Text = "РАБОТАЕТ · порт 5080";
            _lanAddress.Text = $"http://{GetLanIp()}:5080";
            _stop.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _status.Text = "Не удалось запустить сервер: " + ex.Message;
            _start.IsEnabled = true;
            MessageBox.Show(
                "AutoPVZ Server не смог занять порт 5080. Проверь, не запущена ли другая копия программы.\n\n" + ex.Message,
                "AutoPVZ Server", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task StopServerAsync()
    {
        _stop.IsEnabled = false;
        try
        {
            await _host.StopAsync();
            _status.Text = "Остановлен";
        }
        catch (Exception ex) { _status.Text = "Ошибка остановки: " + ex.Message; }
        finally { _start.IsEnabled = true; }
    }

    private static void Copy(string value)
    {
        try { Clipboard.SetText(value); }
        catch { MessageBox.Show("Не удалось скопировать текст.", "AutoPVZ Server"); }
    }

    private static TextBlock Label(string value) => new()
    {
        Text = value, Foreground = Brush("#596579"), Margin = new Thickness(0, 10, 0, 3)
    };
    private static TextBlock Value(TextBlock value)
    {
        value.FontSize = 17;
        value.FontWeight = FontWeights.SemiBold;
        value.Foreground = Brush("#172238");
        value.Margin = new Thickness(0, 0, 0, 2);
        return value;
    }
    private static Button Button(string text) => new()
    {
        Content = text, Padding = new Thickness(12, 8, 12, 8),
        Background = Brush("#E9EEF8"), Foreground = Brush("#172238"),
        BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand
    };
    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    private static string GetLanIp()
    {
        try
        {
            foreach (var network in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up))
            foreach (var address in network.GetIPProperties().UnicastAddresses)
                if (address.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address.Address))
                    return address.Address.ToString();
        }
        catch { }
        return "127.0.0.1";
    }
}
