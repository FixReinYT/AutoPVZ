using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AutoPVZ.Server;

public sealed class ServerWindow : Window
{
    private readonly ServerHost _host = new();
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(3) };
    private readonly TextBlock _status = new();
    private readonly TextBlock _uptime = new();
    private readonly TextBlock _localAddress = new();
    private readonly TextBlock _lanAddress = new();
    private readonly TextBlock _keyText = new();
    private readonly TextBlock _healthResult = new();
    private readonly TextBox _activity = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly Ellipse _statusDot = new() { Width = 12, Height = 12, Fill = Brush("#E6A64C") };
    private readonly Button _start = new() { Content = "▶  ЗАПУСТИТЬ СЕРВЕР" };
    private readonly Button _stop = new() { Content = "■  ОСТАНОВИТЬ", IsEnabled = false };
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Stopwatch _watch = new();
    private bool _blink;

    public ServerWindow()
    {
        Title = "AutoPVZ Neo — Сервер";
        Width = 1040;
        Height = 760;
        MinWidth = 850;
        MinHeight = 650;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush("#080F1C");
        FontFamily = new FontFamily("Segoe UI");
        Content = BuildUi();
        _start.Click += async (_, _) => await StartServerAsync();
        _stop.Click += async (_, _) => await StopServerAsync();
        _clock.Tick += (_, _) => UpdateClock();
        Loaded += async (_, _) => await StartServerAsync();
        Closed += async (_, _) => { _clock.Stop(); _http.Dispose(); await _host.DisposeAsync(); };
    }

    private UIElement BuildUi()
    {
        var root = new DockPanel();
        var header = new Border
        {
            Background = new LinearGradientBrush(Color("#101D32"), Color("#172D4C"), 0),
            Padding = new Thickness(28, 19, 28, 19),
            BorderBrush = Brush("#29496E"),
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var brand = new StackPanel();
        brand.Children.Add(new TextBlock { Text = "AutoPVZ Server", FontSize = 29, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        brand.Children.Add(new TextBlock { Text = "LOCAL API  /  NETWORK GATEWAY  /  DEMO ENVIRONMENT", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brush("#8EABD0"), Margin = new Thickness(1, 3, 0, 0) });
        headerGrid.Children.Add(brand);
        var statusPill = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        statusPill.Children.Add(_statusDot);
        _status.Text = "ЗАПУСК...";
        _status.Foreground = Brush("#F2C36B");
        _status.FontWeight = FontWeights.Bold;
        _status.FontSize = 12;
        _status.Margin = new Thickness(9, 0, 0, 0);
        statusPill.Children.Add(_status);
        Grid.SetColumn(statusPill, 1);
        headerGrid.Children.Add(statusPill);
        header.Child = headerGrid;
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var body = new Grid { Margin = new Thickness(22) };
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var cards = new UniformGrid { Columns = 2, Rows = 2, Margin = new Thickness(0, 0, 0, 14) };
        cards.Children.Add(InfoCard("ЛОКАЛЬНЫЙ АДРЕС", _localAddress, "127.0.0.1 · ЭТОТ ПК", () => Copy("http://127.0.0.1:5080"), "СКОПИРОВАТЬ"));
        cards.Children.Add(InfoCard("АДРЕС В СЕТИ", _lanAddress, "ДЛЯ ДРУГИХ УСТРОЙСТВ", () => Copy(_lanAddress.Text), "СКОПИРОВАТЬ"));
        cards.Children.Add(InfoCard("КЛЮЧ ДОСТУПА", _keyText, "ПЕРЕДАЙ ЕГО ADMIN И TERMINAL", () => Copy(_host.PairingKey), "КОПИРОВАТЬ КЛЮЧ"));
        cards.Children.Add(InfoCard("ВРЕМЯ РАБОТЫ", _uptime, "С МОМЕНТА ЗАПУСКА", () => Copy(_uptime.Text), "КОПИРОВАТЬ"));
        _localAddress.Text = "http://127.0.0.1:5080";
        _lanAddress.Text = $"http://{GetLanIp()}:5080";
        _keyText.Text = _host.PairingKey;
        _uptime.Text = "00:00:00";
        Grid.SetRow(cards, 0);
        body.Children.Add(cards);

        var middle = new Grid();
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });

        var controls = new Border
        {
            Background = Brush("#111F33"), BorderBrush = Brush("#263D5B"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(15), Padding = new Thickness(18), Margin = new Thickness(0, 0, 12, 0)
        };
        var controlPanel = new StackPanel();
        controlPanel.Children.Add(SectionTitle("УПРАВЛЕНИЕ СЕРВЕРОМ"));
        _start.Background = Brush("#147D64");
        _start.Foreground = Brushes.White;
        _start.FontWeight = FontWeights.Bold;
        _start.Padding = new Thickness(15, 12, 15, 12);
        _start.BorderThickness = new Thickness(0);
        _start.HorizontalAlignment = HorizontalAlignment.Stretch;
        _stop.Background = Brush("#572C3A");
        _stop.Foreground = Brush("#FFD5DE");
        _stop.FontWeight = FontWeights.Bold;
        _stop.Padding = new Thickness(15, 12, 15, 12);
        _stop.BorderThickness = new Thickness(0);
        _stop.Margin = new Thickness(0, 9, 0, 0);
        _stop.HorizontalAlignment = HorizontalAlignment.Stretch;
        AddHover(_start, "#1BA783");
        AddHover(_stop, "#75394B");
        controlPanel.Children.Add(_start);
        controlPanel.Children.Add(_stop);

        var test = ActionButton("◉  ПРОВЕРИТЬ API", "#245EA8", "#327DD7");
        test.Margin = new Thickness(0, 13, 0, 0);
        test.HorizontalAlignment = HorizontalAlignment.Stretch;
        test.Click += async (_, _) => await TestApiAsync();
        controlPanel.Children.Add(test);
        var copyAll = ActionButton("▣  СКОПИРОВАТЬ ДАННЫЕ ПОДКЛЮЧЕНИЯ", "#263C5B", "#36577F");
        copyAll.Margin = new Thickness(0, 9, 0, 0);
        copyAll.HorizontalAlignment = HorizontalAlignment.Stretch;
        copyAll.Click += (_, _) => Copy($"Адрес: http://127.0.0.1:5080\nКлюч: {_host.PairingKey}");
        controlPanel.Children.Add(copyAll);
        _healthResult.Text = "API ещё не проверялся.";
        _healthResult.Foreground = Brush("#9DB4D0");
        _healthResult.TextWrapping = TextWrapping.Wrap;
        _healthResult.Margin = new Thickness(0, 15, 0, 0);
        controlPanel.Children.Add(_healthResult);
        controlPanel.Children.Add(new TextBlock
        {
            Text = "Порт 5080 · HTTP · только локальная сеть. Не открывай этот порт в публичный интернет.",
            TextWrapping = TextWrapping.Wrap, Foreground = Brush("#8196B2"), FontSize = 11,
            Margin = new Thickness(0, 17, 0, 0)
        });
        controls.Child = controlPanel;
        middle.Children.Add(controls);

        var activityCard = new Border
        {
            Background = Brush("#111F33"), BorderBrush = Brush("#263D5B"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(15), Padding = new Thickness(16)
        };
        var activityPanel = new DockPanel();
        var activityTitle = SectionTitle("ЖИВАЯ АКТИВНОСТЬ");
        DockPanel.SetDock(activityTitle, Dock.Top);
        activityPanel.Children.Add(activityTitle);
        _activity.Background = Brush("#0B1728");
        _activity.Foreground = Brush("#B8D0EE");
        _activity.BorderThickness = new Thickness(0);
        _activity.FontFamily = new FontFamily("Consolas");
        _activity.FontSize = 11;
        activityPanel.Children.Add(_activity);
        activityCard.Child = activityPanel;
        Grid.SetColumn(activityCard, 1);
        middle.Children.Add(activityCard);

        Grid.SetRow(middle, 1);
        body.Children.Add(middle);

        var footer = new TextBlock
        {
            Text = "AUTO PVZ SERVER  /  СЕРВЕРНАЯ ЧАСТЬ РАБОТАЕТ ОТДЕЛЬНО ОТ ADMIN И TERMINAL",
            Foreground = Brush("#617895"), FontSize = 9, FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0)
        };
        Grid.SetRow(footer, 2);
        body.Children.Add(footer);
        root.Children.Add(body);
        return root;
    }

    private Border InfoCard(string title, TextBlock value, string subtitle, Action copy, string buttonText)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = title, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brush("#8DA6C6") });
        value.FontSize = title == "КЛЮЧ ДОСТУПА" ? 20 : 17;
        value.FontWeight = FontWeights.Bold;
        value.Foreground = Brushes.White;
        value.Margin = new Thickness(0, 9, 0, 4);
        value.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(value);
        panel.Children.Add(new TextBlock { Text = subtitle, FontSize = 9, Foreground = Brush("#7188A7") });
        var button = ActionButton(buttonText, "#203B5E", "#2E5685");
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Margin = new Thickness(0, 11, 0, 0);
        button.Click += (_, _) => copy();
        panel.Children.Add(button);
        return new Border
        {
            Background = Brush("#14243A"), BorderBrush = Brush("#2A4262"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(16), Margin = new Thickness(0, 0, 10, 10),
            Child = panel
        };
    }

    private async Task StartServerAsync()
    {
        _start.IsEnabled = false;
        _status.Text = "ЗАПУСК...";
        _status.Foreground = Brush("#F2C36B");
        try
        {
            await _host.StartAsync();
            _watch.Restart();
            _status.Text = "ONLINE · PORT 5080";
            _status.Foreground = Brush("#65DDAE");
            _statusDot.Fill = Brush("#35D49A");
            _stop.IsEnabled = true;
            _clock.Start();
            AddActivity("SERVER ONLINE · API слушает порт 5080");
            await TestApiAsync();
        }
        catch (Exception ex)
        {
            _status.Text = "ОШИБКА ЗАПУСКА";
            _status.Foreground = Brush("#FF8797");
            _statusDot.Fill = Brush("#FF687C");
            _start.IsEnabled = true;
            AddActivity("ERROR · " + ex.Message);
            MessageBox.Show("AutoPVZ Server не смог запуститься.\n\n" + ex.Message, "AutoPVZ Server", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task StopServerAsync()
    {
        _stop.IsEnabled = false;
        try
        {
            await _host.StopAsync();
            _watch.Stop();
            _clock.Stop();
            _status.Text = "OFFLINE";
            _status.Foreground = Brush("#F2C36B");
            _statusDot.Fill = Brush("#E6A64C");
            _start.IsEnabled = true;
            AddActivity("SERVER STOPPED · сервер остановлен");
        }
        catch (Exception ex) { AddActivity("ERROR · " + ex.Message); }
    }

    private async Task TestApiAsync()
    {
        if (!_host.IsRunning)
        {
            _healthResult.Text = "Сначала запусти сервер.";
            _healthResult.Foreground = Brush("#F2C36B");
            return;
        }
        try
        {
            using var response = await _http.GetAsync("http://127.0.0.1:5080/api/health");
            response.EnsureSuccessStatusCode();
            _healthResult.Text = "✓ API отвечает. Локальный сервер доступен.";
            _healthResult.Foreground = Brush("#65DDAE");
            AddActivity("CHECK · /api/health → HTTP " + (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            _healthResult.Text = "✕ Проверка не прошла: " + ex.Message;
            _healthResult.Foreground = Brush("#FF8797");
            AddActivity("CHECK FAILED · " + ex.Message);
        }
    }

    private void UpdateClock()
    {
        _uptime.Text = _watch.Elapsed.ToString(@"hh\:mm\:ss");
        _blink = !_blink;
        _statusDot.Opacity = _blink ? 1.0 : 0.55;
    }

    private void AddActivity(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}]  {message}";
        _activity.Text = line + Environment.NewLine + _activity.Text;
    }

    private static void Copy(string value)
    {
        try { Clipboard.SetText(value); }
        catch { MessageBox.Show("Не удалось скопировать текст.", "AutoPVZ Server"); }
    }

    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text, FontSize = 11, FontWeight = FontWeights.Bold,
        Foreground = Brush("#9DB5D4"), Margin = new Thickness(0, 0, 0, 12)
    };

    private static Button ActionButton(string text, string background, string hover)
    {
        var button = new Button
        {
            Content = text, Padding = new Thickness(12, 9, 12, 9),
            Background = Brush(background), Foreground = Brushes.White,
            FontWeight = FontWeights.Bold, FontSize = 10, BorderThickness = new Thickness(0),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        AddHover(button, hover);
        return button;
    }

    private static void AddHover(Button button, string hover)
    {
        var normal = button.Background;
        var foreground = button.Foreground;
        button.ClearValue(Control.BackgroundProperty);
        button.ClearValue(Control.ForegroundProperty);
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, normal));
        style.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
        style.Setters.Add(new Setter(Control.PaddingProperty, button.Padding));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, System.Windows.Input.Cursors.Hand));
        style.Triggers.Add(new Trigger { Property = Button.IsMouseOverProperty, Value = true, Setters = { new Setter(Control.BackgroundProperty, Brush(hover)) } });
        style.Triggers.Add(new Trigger { Property = Button.IsPressedProperty, Value = true, Setters = { new Setter(UIElement.OpacityProperty, 0.78) } });
        button.Style = style;
    }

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

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    private static Color Color(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
