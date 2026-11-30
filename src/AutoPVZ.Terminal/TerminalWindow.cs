using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AutoPVZ.Shared;

namespace AutoPVZ.Terminal;

public sealed class TerminalWindow : Window
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private readonly TextBox _apiUrl = new() { Text = "http://127.0.0.1:5080" };
    private readonly TextBox _key = new();
    private readonly TextBox _scan = new();
    private readonly TextBlock _prompt = new();
    private readonly TextBlock _detail = new();
    private readonly TextBlock _status = new();
    private readonly Button _complete = new() { Content = "Подтвердить получение", IsEnabled = false };
    private readonly Button _reject = new() { Content = "Отказаться от заказа", IsEnabled = false };
    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };
    private OrderDto? _current;
    private bool _pollBusy;

    public TerminalWindow()
    {
        Title = "AutoPVZ Terminal";
        Width = 900;
        Height = 700;
        MinWidth = 700;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush("#F1F4F9");
        Content = BuildUi();

        _scan.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await HandleScanAsync();
            }
        };
        _poll.Tick += async (_, _) => await PollAsync();
        _complete.Click += async (_, _) => await CompleteAsync();
        _reject.Click += async (_, _) => await RejectAsync();
        Closed += (_, _) => { _poll.Stop(); _http.Dispose(); };
    }

    private UIElement BuildUi()
    {
        var root = new DockPanel();
        var header = new Border { Background = Brush("#172238"), Padding = new Thickness(24) };
        header.Child = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = "AutoPVZ", FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Brushes.White },
                new TextBlock { Text = "Терминал самообслуживания", FontSize = 15, Foreground = Brush("#C8D2E5"), Margin = new Thickness(0, 5, 0, 0) }
            }
        };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var body = new StackPanel { Margin = new Thickness(28), VerticalAlignment = VerticalAlignment.Top };
        var connection = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(10), Padding = new Thickness(14), BorderBrush = Brush("#E0E5EE"), BorderThickness = new Thickness(1) };
        var connectionPanel = new StackPanel();
        connectionPanel.Children.Add(new TextBlock { Text = "Подключение к AutoPVZ Server", FontWeight = FontWeights.Bold, FontSize = 16, Foreground = Brush("#172238") });
        var urlRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        urlRow.Children.Add(new TextBlock { Text = "Адрес сервера", Width = 110, VerticalAlignment = VerticalAlignment.Center });
        _apiUrl.Width = 300; _apiUrl.Padding = new Thickness(7); urlRow.Children.Add(_apiUrl);
        connectionPanel.Children.Add(urlRow);
        var keyRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        keyRow.Children.Add(new TextBlock { Text = "Ключ", Width = 110, VerticalAlignment = VerticalAlignment.Center });
        _key.Width = 300; _key.Padding = new Thickness(7); keyRow.Children.Add(_key);
        var connect = Button("Проверить связь");
        connect.Margin = new Thickness(10, 0, 0, 0);
        connect.Click += async (_, _) => await CheckConnectionAsync();
        keyRow.Children.Add(connect);
        connectionPanel.Children.Add(keyRow);
        connection.Child = connectionPanel;
        body.Children.Add(connection);

        var scanCard = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(10), Padding = new Thickness(22), Margin = new Thickness(0, 18, 0, 0), BorderBrush = Brush("#E0E5EE"), BorderThickness = new Thickness(1) };
        var scanPanel = new StackPanel();
        _prompt.Text = "Отсканируйте QR-код получения из приложения маркетплейса";
        _prompt.FontSize = 20;
        _prompt.FontWeight = FontWeights.SemiBold;
        _prompt.TextWrapping = TextWrapping.Wrap;
        _prompt.Foreground = Brush("#172238");
        scanPanel.Children.Add(_prompt);
        _scan.FontSize = 23;
        _scan.Height = 58;
        _scan.Padding = new Thickness(12);
        _scan.Margin = new Thickness(0, 18, 0, 12);
        scanPanel.Children.Add(_scan);
        var scanButton = Button("Обработать скан");
        scanButton.Background = Brush("#2858D8");
        scanButton.Foreground = Brushes.White;
        scanButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        scanButton.Click += async (_, _) => await HandleScanAsync();
        scanPanel.Children.Add(scanButton);

        scanPanel.Children.Add(new TextBlock
        {
            Text = "Нет сканера? Для теста используй кнопки ниже или просто введи код с клавиатуры.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("#596579"),
            Margin = new Thickness(0, 12, 0, 4)
        });
        var testButtons = new StackPanel { Orientation = Orientation.Horizontal };
        var testCustomer = Button("Подставить код покупателя");
        testCustomer.Click += async (_, _) => await FillDemoCodeAsync(false);
        var testParcel = Button("Подставить штрихкод посылки");
        testParcel.Margin = new Thickness(8, 0, 0, 0);
        testParcel.Click += async (_, _) => await FillDemoCodeAsync(true);
        testButtons.Children.Add(testCustomer);
        testButtons.Children.Add(testParcel);
        scanPanel.Children.Add(testButtons);

        _detail.Text = "После проверки кода система запросит выдачу посылки.";
        _detail.TextWrapping = TextWrapping.Wrap;
        _detail.Margin = new Thickness(0, 14, 0, 0);
        _detail.Foreground = Brush("#596579");
        scanPanel.Children.Add(_detail);
        scanCard.Child = scanPanel;
        body.Children.Add(scanCard);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
        _complete.Padding = new Thickness(18, 12, 18, 12);
        _complete.Margin = new Thickness(0, 0, 10, 0);
        _complete.Background = Brush("#16834A");
        _complete.Foreground = Brushes.White;
        _reject.Padding = new Thickness(18, 12, 18, 12);
        _reject.Background = Brush("#FCE8E8");
        _reject.Foreground = Brush("#A52A2A");
        actions.Children.Add(_complete);
        actions.Children.Add(_reject);
        body.Children.Add(actions);

        _status.Text = "Ожидание покупателя";
        _status.FontSize = 14;
        _status.Foreground = Brush("#596579");
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        _status.Margin = new Thickness(0, 22, 0, 0);
        body.Children.Add(_status);

        root.Children.Add(body);
        return root;
    }

    private async Task CheckConnectionAsync()
    {
        if (string.IsNullOrWhiteSpace(_key.Text))
        {
            _status.Text = "Сначала вставь ключ подключения из AutoPVZ Server.";
            return;
        }
        try
        {
            var url = _apiUrl.Text.Trim().TrimEnd('/');
            using var response = await _http.GetAsync(url + "/api/health");
            response.EnsureSuccessStatusCode();
            await SendAsync<List<OrderDto>>("/api/orders", HttpMethod.Get);
            _status.Text = "Связь с AutoPVZ Server установлена. Ключ принят.";
            _scan.Focus();
        }
        catch (Exception ex)
        {
            _status.Text = "Нет связи: " + ex.Message;
        }
    }

    private async Task FillDemoCodeAsync(bool parcelCode)
    {
        try
        {
            var order = await SendAsync<OrderDto>("/api/demo/latest", HttpMethod.Get);
            _scan.Text = parcelCode ? order.ParcelCode : order.CustomerCode;
            _scan.Focus();
            _scan.CaretIndex = _scan.Text.Length;
            _status.Text = parcelCode
                ? "Тестовый штрихкод посылки подставлен. Нажми «Обработать скан»."
                : "Тестовый код покупателя подставлен. Нажми «Обработать скан».";
        }
        catch (Exception ex)
        {
            _status.Text = "Не удалось получить тестовый код: " + ex.Message;
        }
    }

    private async Task HandleScanAsync()
    {
        var code = _scan.Text.Trim();
        if (code.Length == 0) return;
        _scan.Clear();

        try
        {
            if (_current is null || _current.Status is "Completed" or "Rejected")
            {
                var result = await SendAsync<ApiMessage>(
                    "/api/terminal/customer-scan", HttpMethod.Post, new ScanRequest(code));
                if (!result.Ok || result.Order is null) throw new InvalidOperationException(result.Message);

                _current = result.Order;
                _prompt.Text = "Заказ найден. Теперь отсканируйте штрихкод на самой посылке.";
                _detail.Text = $"Товар: {_current.ItemName}\nЯчейка: {_current.Cell}\nОплата: {_current.PaymentType}\n" +
                               (_current.IsOversized ? "Крупногабаритный заказ: сотрудник должен контролировать выдачу." : "Оборудование вызвано (симуляция).");
                _status.Text = "Ожидается контрольное сканирование посылки.";
                _complete.IsEnabled = false;
                _reject.IsEnabled = false;
                _poll.Start();
            }
            else if (_current.Status == "Retrieving")
            {
                var result = await SendAsync<ApiMessage>(
                    "/api/terminal/parcel-scan", HttpMethod.Post, new ParcelScanRequest(_current.Id, code));
                if (!result.Ok || result.Order is null) throw new InvalidOperationException(result.Message);

                _current = result.Order;
                _prompt.Text = "Маркировка совпала. Ожидайте подтверждения сотрудника.";
                _detail.Text = $"{_current.ItemName}\nКод посылки проверен. Сотрудник должен подтвердить, что выдан правильный товар.";
                _status.Text = "Ожидается оператор.";
                _poll.Start();
            }
            else
            {
                _status.Text = "Дождитесь завершения текущего заказа или нажмите «Новый покупатель».";
            }
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }
        finally
        {
            _scan.Focus();
        }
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
                _prompt.Text = "Сотрудник подтвердил товар. Заберите посылку.";
                _detail.Text = $"Заказ: {order.ItemName}\nОплата: {order.PaymentType}\nВ демонстрации реальные деньги не списываются.";
                _status.Text = "Заказ готов к выдаче.";
                _complete.IsEnabled = true;
                _reject.IsEnabled = true;
            }
            else if (order.Status == "AwaitingOperator")
            {
                _status.Text = "Сотрудник проверяет выбранную посылку.";
            }
        }
        catch (Exception ex)
        {
            _status.Text = "Потеряна связь с сервером: " + ex.Message;
        }
        finally
        {
            _pollBusy = false;
        }
    }

    private async Task CompleteAsync()
    {
        if (_current is null) return;
        try
        {
            var result = await SendAsync<ApiMessage>("/api/orders/" + _current.Id + "/complete", HttpMethod.Post);
            _status.Text = result.Message;
            ResetForNextCustomer();
        }
        catch (Exception ex) { _status.Text = ex.Message; }
    }

    private async Task RejectAsync()
    {
        if (_current is null) return;
        try
        {
            var result = await SendAsync<ApiMessage>("/api/orders/" + _current.Id + "/reject", HttpMethod.Post);
            _status.Text = result.Message;
            ResetForNextCustomer();
        }
        catch (Exception ex) { _status.Text = ex.Message; }
    }

    private void ResetForNextCustomer()
    {
        _poll.Stop();
        _current = null;
        _complete.IsEnabled = false;
        _reject.IsEnabled = false;
        _prompt.Text = "Отсканируйте QR-код получения следующего покупателя";
        _detail.Text = "Система проверит заказ и запросит автоматическую выдачу.";
        _scan.Clear();
        _scan.Focus();
    }

    private async Task<T> SendAsync<T>(string path, HttpMethod method, object? payload = null)
    {
        var baseUrl = _apiUrl.Text.Trim().TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("Укажите корректный адрес сервера.");

        using var request = new HttpRequestMessage(method, baseUrl + path);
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
            catch (JsonException)
            {
                throw new InvalidOperationException($"Ошибка сервера: {(int)response.StatusCode} {response.ReasonPhrase}");
            }
        }

        return JsonSerializer.Deserialize<T>(text, _json)
               ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
    }

    private static Button Button(string text) => new()
    {
        Content = text,
        Padding = new Thickness(12, 8, 12, 8),
        Background = Brush("#E9EEF8"),
        Foreground = Brush("#172238"),
        BorderThickness = new Thickness(0),
        Cursor = Cursors.Hand
    };

    private static SolidColorBrush Brush(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex));
}
