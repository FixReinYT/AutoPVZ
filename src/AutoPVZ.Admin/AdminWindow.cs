using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using AutoPVZ.Shared;

namespace AutoPVZ.Admin;

public sealed class AdminWindow : Window
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(4) };
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private readonly TextBox _apiUrl = new() { Text = "http://127.0.0.1:5080" };
    private readonly TextBox _key = new();
    private readonly DataGrid _orders = new();
    private readonly TextBox _events = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBox _itemName = new() { Text = "Тестовый заказ: наушники" };
    private readonly TextBox _parcelCode = new() { Text = "BOX-2001" };
    private readonly TextBox _cell = new() { Text = "A-02" };
    private readonly ComboBox _payment = new();
    private readonly CheckBox _oversized = new() { Content = "Крупногабаритный заказ" };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _connection = new() { Text = "Сервер не подключён" };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool _refreshBusy;

    public AdminWindow()
    {
        Title = "AutoPVZ Admin";
        Width = 1280;
        Height = 820;
        MinWidth = 1050;
        MinHeight = 700;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush("#F2F4F8");
        Content = BuildUi();
        _timer.Tick += async (_, _) => await RefreshDataAsync(false);
        Closed += (_, _) => { _timer.Stop(); _http.Dispose(); };
    }

    private UIElement BuildUi()
    {
        var root = new DockPanel();
        var header = new Border { Background = Brush("#172238"), Padding = new Thickness(22) };
        var headerPanel = new StackPanel();
        headerPanel.Children.Add(new TextBlock { Text = "AutoPVZ Admin", FontSize = 27, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        headerPanel.Children.Add(new TextBlock { Text = "Панель сотрудника · подключается к отдельному AutoPVZ Server", Margin = new Thickness(0, 4, 0, 0), Foreground = Brush("#C8D2E5") });
        headerPanel.Children.Add(_connection);
        _connection.Foreground = Brush("#AFC4FF");
        _connection.Margin = new Thickness(0, 7, 0, 0);
        header.Child = headerPanel;
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var body = new Grid { Margin = new Thickness(16) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(370) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new StackPanel();
        left.Children.Add(Heading("Подключение к серверу"));
        left.Children.Add(Label("Адрес сервера"));
        StyleField(_apiUrl);
        left.Children.Add(_apiUrl);
        left.Children.Add(Label("Ключ подключения"));
        StyleField(_key);
        left.Children.Add(_key);
        var connect = Button("Подключиться");
        connect.Background = Brush("#2858D8");
        connect.Foreground = Brushes.White;
        connect.Click += async (_, _) => await ConnectAsync();
        left.Children.Add(connect);
        left.Children.Add(new TextBlock
        {
            Text = "Сначала запусти AutoPVZ Server. Он покажет адрес и ключ. Скопируй их сюда. Если обе программы на одном ПК, адрес: http://127.0.0.1:5080",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("#596579"),
            Margin = new Thickness(0, 10, 0, 18)
        });

        left.Children.Add(Heading("Создать заказ"));
        left.Children.Add(Label("Название товара"));
        StyleField(_itemName);
        left.Children.Add(_itemName);
        left.Children.Add(Label("Штрихкод посылки"));
        StyleField(_parcelCode);
        left.Children.Add(_parcelCode);
        left.Children.Add(Label("Ячейка хранения"));
        StyleField(_cell);
        left.Children.Add(_cell);
        left.Children.Add(Label("Оплата"));
        _payment.Items.Add("После получения");
        _payment.Items.Add("Предоплата");
        _payment.SelectedIndex = 0;
        _payment.Margin = new Thickness(0, 4, 0, 12);
        left.Children.Add(_payment);
        _oversized.Margin = new Thickness(0, 4, 0, 12);
        left.Children.Add(_oversized);
        var create = Button("Создать заказ");
        create.Background = Brush("#2858D8");
        create.Foreground = Brushes.White;
        create.Click += async (_, _) => await CreateOrderAsync();
        left.Children.Add(create);
        _message.Margin = new Thickness(0, 12, 0, 0);
        _message.Foreground = Brush("#1D4DB7");
        left.Children.Add(_message);
        left.Children.Add(new TextBlock
        {
            Text = "Сканер не нужен: код покупателя и штрихкод можно скопировать из заказа и ввести вручную в терминале.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("#596579"),
            Margin = new Thickness(0, 16, 0, 0)
        });
        var leftCard = Card(left);
        leftCard.Margin = new Thickness(0, 0, 12, 0);
        body.Children.Add(leftCard);

        var right = new Grid();
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        ConfigureGrid();

        var orderPanel = new DockPanel();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var refresh = Button("Обновить");
        refresh.Click += async (_, _) => await RefreshDataAsync(true);
        var confirm = Button("Подтвердить посылку");
        confirm.Margin = new Thickness(8, 0, 0, 0);
        confirm.Click += async (_, _) => await ConfirmSelectedAsync();
        var manual = Button("Ручная выдача");
        manual.Margin = new Thickness(8, 0, 0, 0);
        manual.Click += async (_, _) => await ManualSelectedAsync();
        actions.Children.Add(refresh);
        actions.Children.Add(confirm);
        actions.Children.Add(manual);
        DockPanel.SetDock(actions, Dock.Top);
        orderPanel.Children.Add(actions);
        orderPanel.Children.Add(_orders);
        var orderCard = Card(orderPanel);
        Grid.SetRow(orderCard, 0);
        right.Children.Add(orderCard);

        _events.Background = Brush("#111A2A");
        _events.Foreground = Brush("#D7E0F2");
        _events.BorderThickness = new Thickness(0);
        var eventPanel = new StackPanel();
        eventPanel.Children.Add(Heading("Журнал событий"));
        eventPanel.Children.Add(_events);
        var eventCard = Card(eventPanel);
        eventCard.Margin = new Thickness(0, 12, 0, 0);
        Grid.SetRow(eventCard, 1);
        right.Children.Add(eventCard);

        Grid.SetColumn(right, 1);
        body.Children.Add(right);
        root.Children.Add(body);
        return root;
    }

    private void ConfigureGrid()
    {
        _orders.AutoGenerateColumns = false;
        _orders.IsReadOnly = true;
        _orders.CanUserAddRows = false;
        _orders.SelectionMode = DataGridSelectionMode.Single;
        _orders.HeadersVisibility = DataGridHeadersVisibility.Column;
        _orders.Columns.Add(new DataGridTextColumn { Header = "Код покупателя", Binding = new Binding(nameof(OrderDto.CustomerCode)), Width = 140 });
        _orders.Columns.Add(new DataGridTextColumn { Header = "Товар", Binding = new Binding(nameof(OrderDto.ItemName)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _orders.Columns.Add(new DataGridTextColumn { Header = "Штрихкод", Binding = new Binding(nameof(OrderDto.ParcelCode)), Width = 120 });
        _orders.Columns.Add(new DataGridTextColumn { Header = "Ячейка", Binding = new Binding(nameof(OrderDto.Cell)), Width = 75 });
        _orders.Columns.Add(new DataGridTextColumn { Header = "Статус", Binding = new Binding(nameof(OrderDto.Status)), Width = 150 });
    }

    private async Task ConnectAsync()
    {
        if (string.IsNullOrWhiteSpace(_key.Text))
        {
            _message.Text = "Вставь ключ подключения из окна AutoPVZ Server.";
            return;
        }
        try
        {
            var healthUrl = BaseUrl() + "/api/health";
            using var health = await _http.GetAsync(healthUrl);
            health.EnsureSuccessStatusCode();
            var orders = await SendAsync<List<OrderDto>>("/api/orders", HttpMethod.Get);
            _orders.ItemsSource = orders;
            var events = await SendAsync<List<EventDto>>("/api/events", HttpMethod.Get);
            _events.Text = string.Join(Environment.NewLine,
                events.Select(e => $"[{e.Time:HH:mm:ss}] [{e.Level}] {e.Message}"));
            _connection.Text = "Сервер доступен · ключ принят";
            _timer.Start();
        }
        catch (Exception ex)
        {
            _connection.Text = "Нет подключения к серверу";
            _message.Text = "Не удалось подключиться: " + ex.Message;
        }
    }

    private async Task CreateOrderAsync()
    {
        try
        {
            var result = await SendAsync<ApiMessage>("/api/orders", HttpMethod.Post,
                new CreateOrderRequest(_itemName.Text, _parcelCode.Text, _cell.Text,
                    _oversized.IsChecked == true, _payment.SelectedItem?.ToString() ?? "После получения"));
            _message.Text = result.Order is null
                ? result.Message
                : $"{result.Message}\nКод покупателя: {result.Order.CustomerCode}\nШтрихкод посылки: {result.Order.ParcelCode}";
            await RefreshDataAsync(false);
        }
        catch (Exception ex) { _message.Text = "Ошибка создания заказа: " + ex.Message; }
    }

    private async Task ConfirmSelectedAsync()
    {
        if (_orders.SelectedItem is not OrderDto order) { _message.Text = "Выбери заказ в таблице."; return; }
        try
        {
            var result = await SendAsync<ApiMessage>($"/api/orders/{order.Id}/operator-confirm", HttpMethod.Post);
            _message.Text = result.Message;
            await RefreshDataAsync(false);
        }
        catch (Exception ex) { _message.Text = ex.Message; }
    }

    private async Task ManualSelectedAsync()
    {
        if (_orders.SelectedItem is not OrderDto order) { _message.Text = "Выбери заказ в таблице."; return; }
        var answer = MessageBox.Show(
            "Ручная выдача разрешена только после физической проверки товара сотрудником. Продолжить?",
            "Подтверждение ручной выдачи", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            var result = await SendAsync<ApiMessage>($"/api/orders/{order.Id}/manual-release", HttpMethod.Post);
            _message.Text = result.Message;
            await RefreshDataAsync(false);
        }
        catch (Exception ex) { _message.Text = ex.Message; }
    }

    private async Task RefreshDataAsync(bool showErrors)
    {
        if (_refreshBusy || string.IsNullOrWhiteSpace(_key.Text)) return;
        _refreshBusy = true;
        try
        {
            var orders = await SendAsync<List<OrderDto>>("/api/orders", HttpMethod.Get);
            _orders.ItemsSource = orders;
            var events = await SendAsync<List<EventDto>>("/api/events", HttpMethod.Get);
            _events.Text = string.Join(Environment.NewLine,
                events.Select(e => $"[{e.Time:HH:mm:ss}] [{e.Level}] {e.Message}"));
        }
        catch (Exception ex)
        {
            if (showErrors) _message.Text = "Ошибка обновления: " + ex.Message;
            _connection.Text = "Сервер недоступен или неверный ключ";
        }
        finally { _refreshBusy = false; }
    }

    private string BaseUrl()
    {
        var value = _apiUrl.Text.Trim().TrimEnd('/');
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("Укажи корректный адрес сервера.");
        return value;
    }

    private async Task<T> SendAsync<T>(string path, HttpMethod method, object? payload = null)
    {
        using var request = new HttpRequestMessage(method, BaseUrl() + path);
        request.Headers.TryAddWithoutValidation("X-AutoPVZ-Key", _key.Text.Trim());
        if (payload is not null) request.Content = JsonContent.Create(payload);
        using var response = await _http.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            try
            {
                var error = JsonSerializer.Deserialize<ApiMessage>(body, _json);
                throw new InvalidOperationException(error?.Message ?? $"Ошибка сервера: {(int)response.StatusCode}");
            }
            catch (JsonException)
            {
                throw new InvalidOperationException($"Ошибка сервера: {(int)response.StatusCode} {response.ReasonPhrase}");
            }
        }
        return JsonSerializer.Deserialize<T>(body, _json)
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
    }

    private static Border Card(UIElement child) => new()
    {
        Child = child, Background = Brushes.White, CornerRadius = new CornerRadius(12),
        Padding = new Thickness(16), BorderBrush = Brush("#E0E5EE"), BorderThickness = new Thickness(1)
    };
    private static TextBlock Heading(string text) => new()
    {
        Text = text, FontSize = 18, FontWeight = FontWeights.Bold,
        Foreground = Brush("#172238"), Margin = new Thickness(0, 0, 0, 12)
    };
    private static TextBlock Label(string text) => new()
    {
        Text = text, Foreground = Brush("#586579"), Margin = new Thickness(0, 7, 0, 0)
    };
    private static Button Button(string text) => new()
    {
        Content = text, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 4, 0, 4),
        Background = Brush("#E9EEF8"), Foreground = Brush("#172238"),
        BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand
    };
    private static void StyleField(TextBox box)
    {
        box.Height = 34; box.Padding = new Thickness(8, 5, 8, 5); box.Margin = new Thickness(0, 4, 0, 7);
    }
    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
}
