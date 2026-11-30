using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using AutoPVZ.Shared;

namespace AutoPVZ.Terminal;

public sealed class TerminalWindow : Window
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(4) };
    private readonly TextBox _apiUrl = new() { Text = "http://127.0.0.1:5080" };
    private readonly TextBox _key = new();
    private readonly TextBox _scan = new();
    private readonly TextBlock _prompt = new();
    private readonly TextBlock _detail = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock[] _steps = new TextBlock[4];
    private readonly ProgressBar _progress = new() { Minimum = 0, Maximum = 4, Height = 7 };
    private readonly Border _scanZone = new();
    private readonly Button _complete = new() { Content = "ПОДТВЕРДИТЬ ПОЛУЧЕНИЕ", IsEnabled = false };
    private readonly Button _reject = new() { Content = "ОТКАЗАТЬСЯ", IsEnabled = false };
    private readonly Button _nextCustomer = new() { Content = "СЛЕДУЮЩИЙ ПОКУПАТЕЛЬ", IsEnabled = false };
    private readonly CheckBox _sounds = new() { Content = "Звуковые сигналы", IsChecked = true };
    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private readonly DispatcherTimer _pulse = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private OrderDto? _current;
    private bool _pollBusy;
    private bool _pulseOn;

    public TerminalWindow()
    {
        Title = "AutoPVZ Neo — Терминал покупателя";
        Width = 1120;
        Height = 850;
        MinWidth = 850;
        MinHeight = 700;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush("#080F1C");
        FontFamily = new FontFamily("Segoe UI");
        Content = BuildUi();

        _scan.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; await HandleScanAsync(); }
        };
        _poll.Tick += async (_, _) => await PollAsync();
        _pulse.Tick += (_, _) =>
        {
            _pulseOn = !_pulseOn;
            if (_current is null || _current.Status is "Completed" or "Rejected")
                _scanZone.BorderBrush = Brush("#274467");
            else
                _scanZone.BorderBrush = Brush(_pulseOn ? "#47A5FF" : "#285C91");
        };
        _complete.Click += async (_, _) => await CompleteAsync();
        _reject.Click += async (_, _) => await RejectAsync();
        _nextCustomer.Click += (_, _) => ResetForNextCustomer();
        Closed += (_, _) => { _poll.Stop(); _pulse.Stop(); _http.Dispose(); };
        _pulse.Start();
        UpdateStage(0, "Терминал готов. Ожидается покупатель.");
    }

    private UIElement BuildUi()
    {
        var root = new DockPanel();
        var header = new Border
        {
            Background = new LinearGradientBrush(Color("#101D32"), Color("#172D4C"), 0),
            Padding = new Thickness(28, 18, 28, 18),
            BorderBrush = Brush("#29496E"),
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var brand = new StackPanel();
        brand.Children.Add(new TextBlock { Text = "AutoPVZ", FontSize = 29, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        brand.Children.Add(new TextBlock { Text = "SMART PICKUP TERMINAL  /  ТЕРМИНАЛ САМООБСЛУЖИВАНИЯ", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brush("#8EABD0"), Margin = new Thickness(1, 3, 0, 0) });
        headerGrid.Children.Add(brand);
        var online = new TextBlock { Text = "● DEMO MODE", Foreground = Brush("#66DDB0"), FontWeight = FontWeights.Bold, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(online, 1);
        headerGrid.Children.Add(online);
        header.Child = headerGrid;
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var body = new Grid { Margin = new Thickness(24) };
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var connection = new Border
        {
            Background = Brush("#111F33"), BorderBrush = Brush("#263D5B"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(13), Margin = new Thickness(0, 0, 0, 13)
        };
        var connectGrid = new Grid();
        connectGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        connectGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        connectGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var urlStack = new StackPanel();
        urlStack.Children.Add(Label("АДРЕС СЕРВЕРА"));
        StyleField(_apiUrl);
        urlStack.Children.Add(_apiUrl);
        connectGrid.Children.Add(urlStack);
        var keyStack = new StackPanel { Margin = new Thickness(12, 0, 12, 0) };
        keyStack.Children.Add(Label("КЛЮЧ ДОСТУПА"));
        StyleField(_key);
        keyStack.Children.Add(_key);
        Grid.SetColumn(keyStack, 1);
        connectGrid.Children.Add(keyStack);
        var connect = ActionButton("ПРОВЕРИТЬ СВЯЗЬ", "#245EA8", "#327DD7");
        connect.VerticalAlignment = VerticalAlignment.Bottom;
        connect.Margin = new Thickness(0, 0, 0, 8);
        connect.Click += async (_, _) => await CheckConnectionAsync();
        Grid.SetColumn(connect, 2);
        connectGrid.Children.Add(connect);
        connection.Child = connectGrid;
        Grid.SetRow(connection, 0);
        body.Children.Add(connection);

        var stepsCard = new Border
        {
            Background = Brush("#111F33"), BorderBrush = Brush("#263D5B"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 13)
        };
        var stepsPanel = new StackPanel();
        var stepsRow = new UniformGrid { Columns = 4 };
        var names = new[] { "01  QR ПОКУПАТЕЛЯ", "02  ШТРИХКОД ТОВАРА", "03  ПРОВЕРКА ОПЕРАТОРА", "04  ПОЛУЧЕНИЕ" };
        for (var i = 0; i < 4; i++)
        {
            var step = new TextBlock
            {
                Text = names[i],
                Foreground = Brush("#7186A4"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(3, 0, 3, 10)
            };
            _steps[i] = step;
            stepsRow.Children.Add(step);
        }
        stepsPanel.Children.Add(stepsRow);
        _progress.Foreground = Brush("#35C99A");
        _progress.Background = Brush("#233A56");
        stepsPanel.Children.Add(_progress);
        stepsCard.Child = stepsPanel;
        Grid.SetRow(stepsCard, 1);
        body.Children.Add(stepsCard);

        var center = new Grid();
        center.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        center.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });

        _scanZone.Background = Brush("#12243B");
        _scanZone.BorderBrush = Brush("#274467");
        _scanZone.BorderThickness = new Thickness(2);
        _scanZone.CornerRadius = new CornerRadius(18);
        _scanZone.Padding = new Thickness(25);
        var scanPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var scanIcon = new TextBlock { Text = "▦", FontSize = 62, Foreground = Brush("#55A8FF"), HorizontalAlignment = HorizontalAlignment.Center };
        scanPanel.Children.Add(scanIcon);
        _prompt.Text = "ОТСКАНИРУЙТЕ QR-КОД";
        _prompt.FontSize = 24;
        _prompt.FontWeight = FontWeights.Bold;
        _prompt.Foreground = Brushes.White;
        _prompt.TextAlignment = TextAlignment.Center;
        _prompt.TextWrapping = TextWrapping.Wrap;
        _prompt.Margin = new Thickness(0, 10, 0, 6);
        scanPanel.Children.Add(_prompt);
        var sub = new TextBlock
        {
            Text = "Наведите сканер или введите код вручную",
            FontSize = 12,
            Foreground = Brush("#9CB1CC"),
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 18)
        };
        scanPanel.Children.Add(sub);
        _scan.FontSize = 21;
        _scan.Height = 54;
        _scan.Padding = new Thickness(12);
        _scan.Background = Brush("#0B1728");
        _scan.Foreground = Brushes.White;
        _scan.CaretBrush = Brushes.White;
        _scan.BorderBrush = Brush("#3C6591");
        _scan.BorderThickness = new Thickness(1);
        _scan.Margin = new Thickness(0, 0, 0, 12);
        scanPanel.Children.Add(_scan);
        var process = ActionButton("ПРОВЕРИТЬ КОД  →", "#176D9D", "#218EC7");
        process.HorizontalAlignment = HorizontalAlignment.Stretch;
        process.Height = 48;
        process.Click += async (_, _) => await HandleScanAsync();
        scanPanel.Children.Add(process);

        var demoTitle = new TextBlock { Text = "БЫСТРЫЕ ДЕМО-КНОПКИ", Foreground = Brush("#8DA6C6"), FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 18, 0, 8) };
        scanPanel.Children.Add(demoTitle);
        var demoRow = new UniformGrid { Columns = 2 };
        var demoCustomer = ActionButton("▦  QR ПОКУПАТЕЛЯ", "#263C5B", "#36577F");
        demoCustomer.Margin = new Thickness(0, 0, 6, 0);
        demoCustomer.Click += async (_, _) => await ScanDemoAsync(false);
        var demoParcel = ActionButton("▣  ШТРИХКОД ПОСЫЛКИ", "#263C5B", "#36577F");
        demoParcel.Margin = new Thickness(6, 0, 0, 0);
        demoParcel.Click += async (_, _) => await ScanDemoAsync(true);
        demoRow.Children.Add(demoCustomer);
        demoRow.Children.Add(demoParcel);
        scanPanel.Children.Add(demoRow);
        _sounds.Margin = new Thickness(0, 14, 0, 0);
        _sounds.Foreground = Brush("#9CB1CC");
        scanPanel.Children.Add(_sounds);
        _scanZone.Child = scanPanel;
        Grid.SetColumn(_scanZone, 0);
        center.Children.Add(_scanZone);

        var info = new Border
        {
            Background = Brush("#111F33"), BorderBrush = Brush("#263D5B"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18), Padding = new Thickness(22), Margin = new Thickness(14, 0, 0, 0)
        };
        var infoPanel = new StackPanel();
        infoPanel.Children.Add(new TextBlock { Text = "ИНФОРМАЦИЯ О ЗАКАЗЕ", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brush("#8DA6C6") });
        _detail.Text = "После сканирования здесь появятся товар, ячейка хранения и статус автоматической выдачи.";
        _detail.Foreground = Brush("#D4E2F4");
        _detail.FontSize = 15;
        _detail.TextWrapping = TextWrapping.Wrap;
        _detail.Margin = new Thickness(0, 16, 0, 16);
        infoPanel.Children.Add(_detail);
        var divider = new Border { Height = 1, Background = Brush("#263D5B"), Margin = new Thickness(0, 0, 0, 14) };
        infoPanel.Children.Add(divider);
        _status.Text = "ОЖИДАНИЕ ПОКУПАТЕЛЯ";
        _status.Foreground = Brush("#68C7FF");
        _status.FontSize = 13;
        _status.FontWeight = FontWeights.Bold;
        _status.TextWrapping = TextWrapping.Wrap;
        infoPanel.Children.Add(_status);
        var actionSpacer = new Border { Height = 18 };
        infoPanel.Children.Add(actionSpacer);
        _complete.Height = 48;
        _complete.Margin = new Thickness(0, 0, 0, 9);
        _complete.HorizontalAlignment = HorizontalAlignment.Stretch;
        _complete.Background = Brush("#147A5B");
        _complete.Foreground = Brushes.White;
        _complete.BorderThickness = new Thickness(0);
        _complete.FontWeight = FontWeights.Bold;
        _complete.Click += async (_, _) => await CompleteAsync();
        infoPanel.Children.Add(_complete);
        _reject.Height = 42;
        _reject.HorizontalAlignment = HorizontalAlignment.Stretch;
        _reject.Background = Brush("#572C3A");
        _reject.Foreground = Brush("#FFD5DE");
        _reject.BorderThickness = new Thickness(0);
        _reject.FontWeight = FontWeights.Bold;
        _reject.Click += async (_, _) => await RejectAsync();
        infoPanel.Children.Add(_reject);
        _nextCustomer.Height = 46;
        _nextCustomer.Margin = new Thickness(0, 9, 0, 0);
        _nextCustomer.HorizontalAlignment = HorizontalAlignment.Stretch;
        _nextCustomer.Background = Brush("#245EA8");
        _nextCustomer.Foreground = Brushes.White;
        _nextCustomer.BorderThickness = new Thickness(0);
        _nextCustomer.FontWeight = FontWeights.Bold;
        _nextCustomer.Click += (_, _) => ResetForNextCustomer();
        infoPanel.Children.Add(_nextCustomer);
        info.Child = infoPanel;
        Grid.SetColumn(info, 1);
        center.Children.Add(info);

        Grid.SetRow(center, 2);
        body.Children.Add(center);

        var footer = new TextBlock
        {
            Text = "AUTO PVZ  /  DEMONSTRATION BUILD  ·  ОПЛАТА НЕ ПРОВОДИТСЯ  ·  РЕАЛЬНОЕ ОБОРУДОВАНИЕ НЕ ПОДКЛЮЧЕНО",
            Foreground = Brush("#617895"),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 13, 0, 0)
        };
        Grid.SetRow(footer, 3);
        body.Children.Add(footer);
        root.Children.Add(body);
        return root;
    }

    private async Task CheckConnectionAsync()
    {
        if (string.IsNullOrWhiteSpace(_key.Text)) { _status.Text = "СНАЧАЛА ВСТАВЬ КЛЮЧ ИЗ ОКНА SERVER"; return; }
        try
        {
            using var response = await _http.GetAsync(BaseUrl() + "/api/health");
            response.EnsureSuccessStatusCode();
            await SendAsync<List<OrderDto>>("/api/orders", HttpMethod.Get);
            _status.Text = "● СЕРВЕР НА СВЯЗИ. ТЕРМИНАЛ ГОТОВ.";
            _status.Foreground = Brush("#65DDAE");
            _scan.Focus();
            if (_sounds.IsChecked == true) System.Media.SystemSounds.Asterisk.Play();
        }
        catch (Exception ex) { _status.Text = "НЕТ СВЯЗИ: " + ex.Message; _status.Foreground = Brush("#FF8797"); }
    }

    private async Task ScanDemoAsync(bool parcel)
    {
        try
        {
            if (parcel && _current is null)
            {
                SetError("Сначала нажми «QR покупателя», чтобы открыть заказ.");
                return;
            }

            var code = parcel
                ? _current!.ParcelCode
                : (await SendAsync<OrderDto>("/api/demo/latest", HttpMethod.Get)).CustomerCode;

            _scan.Text = code;
            _scan.Focus();
            _scan.CaretIndex = _scan.Text.Length;
            await HandleScanAsync();
        }
        catch (Exception ex) { SetError("Не удалось получить демо-код: " + ex.Message); }
    }

    private async Task HandleScanAsync()
    {
        var code = _scan.Text.Trim();
        if (code.Length == 0) { SetError("Введите или подставьте код."); return; }
        _scan.Clear();
        try
        {
            if (_current is null)
            {
                var result = await SendAsync<ApiMessage>("/api/terminal/customer-scan", HttpMethod.Post, new ScanRequest(code));
                if (!result.Ok || result.Order is null) throw new InvalidOperationException(result.Message);
                _current = result.Order;
                _prompt.Text = "ЗАКАЗ НАЙДЕН";
                _detail.Text = $"ТОВАР\n{_current.ItemName}\n\nЯЧЕЙКА\n{_current.Cell}\n\nОПЛАТА\n{_current.PaymentType}\n\n" +
                               (_current.IsOversized ? "КРУПНОГАБАРИТНЫЙ ЗАКАЗ · НУЖЕН КОНТРОЛЬ ОПЕРАТОРА" : "КОМАНДА НА ОБОРУДОВАНИЕ ОТПРАВЛЕНА (СИМУЛЯЦИЯ)");
                UpdateStage(1, "QR-код покупателя принят. Ожидается маркировка посылки.");
                _poll.Start();
                Beep();
            }
            else if (_current.Status == "Retrieving")
            {
                var result = await SendAsync<ApiMessage>("/api/terminal/parcel-scan", HttpMethod.Post, new ParcelScanRequest(_current.Id, code));
                if (!result.Ok || result.Order is null) throw new InvalidOperationException(result.Message);
                _current = result.Order;
                _prompt.Text = "МАРКИРОВКА СОВПАЛА";
                _detail.Text = $"{_current.ItemName}\n\nШТРИХКОД ПРОВЕРЕН. ОЖИДАЕТСЯ ПОДТВЕРЖДЕНИЕ СОТРУДНИКА.";
                UpdateStage(2, "Штрихкод совпал. Сотрудник проверяет товар.");
                Beep();
            }
            else
            {
                SetError("Текущий заказ уже обрабатывается. Дождитесь подтверждения сотрудника.");
            }
        }
        catch (Exception ex) { SetError(ex.Message); }
        finally { _scan.Focus(); }
    }

    private async Task PollAsync()
    {
        if (_pollBusy || _current is null) return;
        _pollBusy = true;
        try
        {
            var order = await SendAsync<OrderDto>("/api/orders/" + Uri.EscapeDataString(_current.Id), HttpMethod.Get);
            _current = order;
            if (order.Status == "ReadyForCustomer")
            {
                _poll.Stop();
                _prompt.Text = "ПОСЫЛКА ГОТОВА";
                _detail.Text = $"ЗАКАЗ\n{order.ItemName}\n\nПРОВЕРКА СОТРУДНИКА ПРОЙДЕНА. МОЖНО ЗАБРАТЬ ПОСЫЛКУ.";
                UpdateStage(3, "Оператор подтвердил правильность посылки. Завершите получение.");
                _complete.IsEnabled = true;
                _reject.IsEnabled = true;
                Beep();
            }
            else if (order.Status == "AwaitingOperator")
            {
                _status.Text = "● ОЖИДАНИЕ ПРОВЕРКИ СОТРУДНИКА";
                _status.Foreground = Brush("#F2C36B");
            }
        }
        catch (Exception ex) { SetError("Связь с сервером потеряна: " + ex.Message); }
        finally { _pollBusy = false; }
    }

    private async Task CompleteAsync()
    {
        if (_current is null) return;
        try
        {
            var result = await SendAsync<ApiMessage>("/api/orders/" + _current.Id + "/complete", HttpMethod.Post);
            if (!result.Ok) throw new InvalidOperationException(result.Message);
            _current = result.Order;
            _poll.Stop();
            _prompt.Text = "✓  ЗАКАЗ ВЫДАН";
            _detail.Text = "Спасибо! Получение завершено.\n\nДанные заказа сохранены в истории.";
            UpdateStage(4, "УСПЕШНО. Можно пригласить следующего покупателя.");
            _complete.IsEnabled = false;
            _reject.IsEnabled = false;
            _nextCustomer.IsEnabled = true;
            Beep();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    private async Task RejectAsync()
    {
        if (_current is null) return;
        try
        {
            var result = await SendAsync<ApiMessage>("/api/orders/" + _current.Id + "/reject", HttpMethod.Post);
            if (!result.Ok) throw new InvalidOperationException(result.Message);
            _current = result.Order;
            _poll.Stop();
            _prompt.Text = "ОТКАЗ ЗАРЕГИСТРИРОВАН";
            _detail.Text = "Покупатель отказался от заказа.\n\nСотрудник должен обработать физический возврат.";
            UpdateStage(4, "Отказ записан. Ожидается следующий покупатель.");
            _complete.IsEnabled = false;
            _reject.IsEnabled = false;
            _nextCustomer.IsEnabled = true;
            Beep();
        }
        catch (Exception ex) { SetError(ex.Message); }
    }

    private void ResetForNextCustomer()
    {
        _poll.Stop();
        _current = null;
        _complete.IsEnabled = false;
        _reject.IsEnabled = false;
        _nextCustomer.IsEnabled = false;
        _prompt.Text = "ОТСКАНИРУЙТЕ QR-КОД";
        _detail.Text = "После сканирования здесь появятся товар, ячейка хранения и статус автоматической выдачи.";
        _scan.Clear();
        UpdateStage(0, "Терминал готов. Ожидается следующий покупатель.");
        _scan.Focus();
    }

    private void UpdateStage(int stage, string status)
    {
        _progress.Value = stage;
        var names = new[] { "01  QR ПОКУПАТЕЛЯ", "02  ШТРИХКОД ТОВАРА", "03  ПРОВЕРКА ОПЕРАТОРА", "04  ПОЛУЧЕНИЕ" };
        for (var i = 0; i < _steps.Length; i++)
        {
            _steps[i].Text = (i < stage ? "✓  " : i == stage ? "●  " : "○  ") + names[i];
            _steps[i].Foreground = Brush(i < stage ? "#55D7A8" : i == stage ? "#65B8FF" : "#7186A4");
        }
        _status.Text = status.ToUpperInvariant();
        _status.Foreground = Brush(stage == 4 ? "#65DDAE" : stage == 0 ? "#68C7FF" : "#F2C36B");
        _scanZone.BorderBrush = Brush(stage == 4 ? "#35B783" : "#274467");
    }

    private void SetError(string message)
    {
        _status.Text = "⚠  " + message.ToUpperInvariant();
        _status.Foreground = Brush("#FF8797");
        if (_sounds.IsChecked == true) System.Media.SystemSounds.Hand.Play();
    }

    private void Beep()
    {
        if (_sounds.IsChecked == true) System.Media.SystemSounds.Asterisk.Play();
    }

    private string BaseUrl()
    {
        var value = _apiUrl.Text.Trim().TrimEnd('/');
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("Укажите корректный адрес сервера.");
        return value;
    }

    private async Task<T> SendAsync<T>(string path, HttpMethod method, object? payload = null)
    {
        using var request = new HttpRequestMessage(method, BaseUrl() + path);
        request.Headers.TryAddWithoutValidation("X-AutoPVZ-Key", _key.Text.Trim());
        if (payload is not null) request.Content = JsonContent.Create(payload);
        using var response = await _http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            try
            {
                var error = JsonSerializer.Deserialize<ApiMessage>(text, _json);
                throw new InvalidOperationException(error?.Message ?? $"Ошибка сервера: {(int)response.StatusCode}");
            }
            catch (JsonException) { throw new InvalidOperationException($"Ошибка сервера: {(int)response.StatusCode} {response.ReasonPhrase}"); }
        }
        return JsonSerializer.Deserialize<T>(text, _json) ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
    }

    private static TextBlock Label(string text) => new()
    {
        Text = text, Foreground = Brush("#8DA6C6"), FontSize = 10,
        FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 3)
    };

    private static Button ActionButton(string text, string background, string hover)
    {
        var button = new Button
        {
            Content = text, Padding = new Thickness(13, 10, 13, 10),
            Background = Brush(background), Foreground = Brushes.White,
            FontWeight = FontWeights.Bold, FontSize = 11,
            BorderThickness = new Thickness(0), Cursor = Cursors.Hand
        };
        var normal = button.Background;
        button.ClearValue(Control.BackgroundProperty);
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, normal));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        style.Setters.Add(new Setter(Control.PaddingProperty, button.Padding));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        style.Triggers.Add(new Trigger { Property = Button.IsMouseOverProperty, Value = true, Setters = { new Setter(Control.BackgroundProperty, Brush(hover)) } });
        style.Triggers.Add(new Trigger { Property = Button.IsPressedProperty, Value = true, Setters = { new Setter(Control.BackgroundProperty, Brush("#16314D")), new Setter(UIElement.OpacityProperty, 0.82) } });
        button.Style = style;
        return button;
    }

    private static void StyleField(TextBox box)
    {
        box.Height = 34; box.Padding = new Thickness(8, 5, 8, 5);
        box.Margin = new Thickness(0, 3, 0, 7);
        box.Background = Brush("#0A1728"); box.Foreground = Brushes.White;
        box.CaretBrush = Brushes.White; box.BorderBrush = Brush("#355779");
    }

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    private static Color Color(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
