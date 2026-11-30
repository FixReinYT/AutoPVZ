using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
    private readonly DataGrid _history = new();
    private readonly TextBox _events = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBox _itemName = new() { Text = "Тестовый заказ: наушники" };
    private readonly TextBox _parcelCode = new() { Text = "BOX-2001" };
    private readonly TextBox _cell = new() { Text = "A-02" };
    private readonly ComboBox _payment = new();
    private readonly CheckBox _oversized = new() { Content = "Крупногабаритный заказ" };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _connection = new() { Text = "● Сервер не подключён" };
    private readonly TextBlock _activeCount = new() { Text = "—" };
    private readonly TextBlock _historyCount = new() { Text = "—" };
    private readonly TextBlock _waitingCount = new() { Text = "—" };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool _refreshBusy;

    public AdminWindow()
    {
        Title = "AutoPVZ — Панель оператора";
        Width = 1380;
        Height = 900;
        MinWidth = 1120;
        MinHeight = 740;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush("#F3F5FA");
        FontFamily = new FontFamily("Segoe UI");
        Content = BuildUi();
        _timer.Tick += async (_, _) => await RefreshDataAsync(false);
        Closed += (_, _) => { _timer.Stop(); _http.Dispose(); };
    }

    private UIElement BuildUi()
    {
        var root = new DockPanel();

        var header = new Border
        {
            Background = new LinearGradientBrush(Color("#17243B"), Color("#263D62"), 0),
            Padding = new Thickness(26, 20, 26, 20)
        };
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleStack = new StackPanel();
        titleStack.Children.Add(new TextBlock { Text = "AutoPVZ", FontSize = 29, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        titleStack.Children.Add(new TextBlock { Text = "ПАНЕЛЬ ОПЕРАТОРА  /  УПРАВЛЕНИЕ ВЫДАЧЕЙ", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brush("#B8C8E0"), Margin = new Thickness(1, 4, 0, 0) });
        headerGrid.Children.Add(titleStack);
        _connection.Foreground = Brush("#F4C46B");
        _connection.FontSize = 13;
        _connection.FontWeight = FontWeights.SemiBold;
        _connection.VerticalAlignment = VerticalAlignment.Center;
        _connection.Margin = new Thickness(20, 0, 0, 0);
        Grid.SetColumn(_connection, 1);
        headerGrid.Children.Add(_connection);
        header.Child = headerGrid;
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var body = new Grid { Margin = new Thickness(18) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var leftContent = new StackPanel();
        leftContent.Children.Add(BuildConnectionCard());
        leftContent.Children.Add(BuildCreateCard());
        var leftScroll = new ScrollViewer
        {
            Content = leftContent,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Grid.SetColumn(leftScroll, 0);
        body.Children.Add(leftScroll);

        var right = new Grid { Margin = new Thickness(14, 0, 0, 0) };
        right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(175) });

        var stats = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        stats.ColumnDefinitions.Add(new ColumnDefinition());
        stats.ColumnDefinitions.Add(new ColumnDefinition());
        stats.ColumnDefinitions.Add(new ColumnDefinition());
        stats.Children.Add(BuildStatCard("АКТИВНЫЕ ЗАКАЗЫ", _activeCount, "#3974E8"));
        var historyCard = BuildStatCard("ЗАВЕРШЕНО / ОТКАЗЫ", _historyCount, "#269A72");
        Grid.SetColumn(historyCard, 1);
        stats.Children.Add(historyCard);
        var waitingCard = BuildStatCard("ЖДУТ ПРОВЕРКИ", _waitingCount, "#D99A32");
        Grid.SetColumn(waitingCard, 2);
        stats.Children.Add(waitingCard);
        Grid.SetRow(stats, 0);
        right.Children.Add(stats);

        var ordersCard = new Border
        {
            Background = Brushes.White,
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(14),
            BorderBrush = Brush("#E3E8F1"),
            BorderThickness = new Thickness(1)
        };
        var orderPanel = new DockPanel();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        var refresh = Button("↻  Обновить", true);
        refresh.Click += async (_, _) => await RefreshDataAsync(true);
        var confirm = Button("Подтвердить посылку", true);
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

        ConfigureGrid(_orders);
        ConfigureGrid(_history);
        var tabs = new TabControl { Background = Brushes.White, BorderThickness = new Thickness(0) };
        tabs.Items.Add(new TabItem
        {
            Header = "  Активные заказы  ",
            Content = _orders,
            Padding = new Thickness(12, 7, 12, 7)
        });
        tabs.Items.Add(new TabItem
        {
            Header = "  История  ",
            Content = _history,
            Padding = new Thickness(12, 7, 12, 7)
        });
        orderPanel.Children.Add(tabs);
        ordersCard.Child = orderPanel;
        Grid.SetRow(ordersCard, 1);
        right.Children.Add(ordersCard);

        var eventCard = new Border
        {
            Background = Brush("#18243A"),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(15),
            Margin = new Thickness(0, 12, 0, 0)
        };
        var eventPanel = new DockPanel();
        var eventTitle = new TextBlock
        {
            Text = "ЖУРНАЛ СОБЫТИЙ",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = Brush("#AFC1DC"),
            Margin = new Thickness(0, 0, 0, 8)
        };
        DockPanel.SetDock(eventTitle, Dock.Top);
        eventPanel.Children.Add(eventTitle);
        _events.Background = Brushes.Transparent;
        _events.Foreground = Brush("#E2EAF5");
        _events.BorderThickness = new Thickness(0);
        _events.FontFamily = new FontFamily("Consolas");
        _events.FontSize = 12;
        eventPanel.Children.Add(_events);
        eventCard.Child = eventPanel;
        Grid.SetRow(eventCard, 2);
        right.Children.Add(eventCard);

        Grid.SetColumn(right, 1);
        body.Children.Add(right);
        root.Children.Add(body);
        return root;
    }

    private UIElement BuildConnectionCard()
    {
        var panel = new StackPanel();
        panel.Children.Add(SectionTitle("Подключение"));
        panel.Children.Add(Label("Адрес сервера"));
        StyleField(_apiUrl);
        panel.Children.Add(_apiUrl);
        panel.Children.Add(Label("Ключ подключения"));
        StyleField(_key);
        panel.Children.Add(_key);
        var connect = Button("Подключиться к серверу", true);
        connect.HorizontalAlignment = HorizontalAlignment.Stretch;
        connect.Click += async (_, _) => await ConnectAsync();
        panel.Children.Add(connect);
        panel.Children.Add(new TextBlock
        {
            Text = "Для одного компьютера: http://127.0.0.1:5080",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("#718096"),
            FontSize = 11,
            Margin = new Thickness(0, 8, 0, 0)
        });
        return Card(panel);
    }

    private UIElement BuildCreateCard()
    {
        var panel = new StackPanel();
        panel.Children.Add(SectionTitle("Новый заказ"));
        panel.Children.Add(Label("Название товара"));
        StyleField(_itemName);
        panel.Children.Add(_itemName);
        panel.Children.Add(Label("Штрихкод посылки"));
        StyleField(_parcelCode);
        panel.Children.Add(_parcelCode);
        panel.Children.Add(Label("Ячейка хранения"));
        StyleField(_cell);
        panel.Children.Add(_cell);
        panel.Children.Add(Label("Тип оплаты"));
        _payment.Items.Add("После получения");
        _payment.Items.Add("Предоплата");
        _payment.SelectedIndex = 0;
        _payment.Margin = new Thickness(0, 5, 0, 12);
        panel.Children.Add(_payment);
        _oversized.Margin = new Thickness(0, 2, 0, 12);
        _oversized.Foreground = Brush("#46546A");
        panel.Children.Add(_oversized);
        var create = Button("+  Создать заказ", true);
        create.HorizontalAlignment = HorizontalAlignment.Stretch;
        create.Click += async (_, _) => await CreateOrderAsync();
        panel.Children.Add(create);
        _message.Margin = new Thickness(0, 12, 0, 0);
        _message.Foreground = Brush("#2858D8");
        _message.FontWeight = FontWeights.SemiBold;
        panel.Children.Add(_message);
        panel.Children.Add(new TextBlock
        {
            Text = "Тестирование без сканера: коды покупателя и посылки можно подставить в Terminal вручную.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("#718096"),
            FontSize = 11,
            Margin = new Thickness(0, 14, 0, 0)
        });
        var card = Card(panel);
        card.Margin = new Thickness(0, 14, 0, 14);
        return card;
    }

    private static Border BuildStatCard(string caption, TextBlock value, string accent)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = caption,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = Brush("#718096")
        });
        value.FontSize = 27;
        value.FontWeight = FontWeights.Bold;
        value.Foreground = Brush("#1C2B43");
        value.Margin = new Thickness(0, 5, 0, 0);
        panel.Children.Add(value);
        return new Border
        {
            Background = Brushes.White,
            CornerRadius = new CornerRadius(11),
            BorderBrush = Brush("#E3E8F1"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(15, 11, 15, 11),
            Margin = new Thickness(0, 0, 9, 0),
            Child = panel
        };
    }

    private void ConfigureGrid(DataGrid grid)
    {
        grid.AutoGenerateColumns = false;
        grid.IsReadOnly = true;
        grid.CanUserAddRows = false;
        grid.SelectionMode = DataGridSelectionMode.Single;
        grid.HeadersVisibility = DataGridHeadersVisibility.Column;
        grid.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal;
        grid.HorizontalGridLinesBrush = Brush("#E8EDF4");
        grid.RowBackground = Brushes.White;
        grid.AlternatingRowBackground = Brush("#F7F9FC");
        grid.Background = Brushes.White;
        grid.BorderThickness = new Thickness(0);
        grid.RowHeight = 42;
        grid.FontSize = 13;
        grid.ColumnHeaderHeight = 39;

        var headerStyle = new Style(typeof(DataGridColumnHeader));
        headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#F1F4F9")));
        headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#52627A")));
        headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 5, 9, 5)));
        grid.ColumnHeaderStyle = headerStyle;

        var rowStyle = new Style(typeof(DataGridRow));
        rowStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(4)));
        rowStyle.Triggers.Add(new DataTrigger
        {
            Binding = new Binding(nameof(OrderDto.Status)),
            Value = "AwaitingOperator",
            Setters = { new Setter(Control.BackgroundProperty, Brush("#FFF7E6")) }
        });
        rowStyle.Triggers.Add(new DataTrigger
        {
            Binding = new Binding(nameof(OrderDto.Status)),
            Value = "ReadyForCustomer",
            Setters = { new Setter(Control.BackgroundProperty, Brush("#EAF8F1")) }
        });
        grid.RowStyle = rowStyle;

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "КОД ПОКУПАТЕЛЯ",
            Binding = new Binding(nameof(OrderDto.CustomerCode)),
            Width = 145
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "ТОВАР",
            Binding = new Binding(nameof(OrderDto.ItemName)),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "ЯЧЕЙКА",
            Binding = new Binding(nameof(OrderDto.Cell)),
            Width = 78
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "ОПЛАТА",
            Binding = new Binding(nameof(OrderDto.PaymentType)),
            Width = 125
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "СТАТУС",
            Binding = new Binding(nameof(OrderDto.Status)) { Converter = new StatusConverter() },
            Width = 165
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "СОЗДАН",
            Binding = new Binding(nameof(OrderDto.CreatedAt)) { StringFormat = "dd.MM  HH:mm" },
            Width = 112
        });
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
            using var health = await _http.GetAsync(BaseUrl() + "/api/health");
            health.EnsureSuccessStatusCode();
            await SendAsync<List<OrderDto>>("/api/orders", HttpMethod.Get);
            _connection.Text = "● Сервер подключён";
            _connection.Foreground = Brush("#8BE0B2");
            _timer.Start();
            await RefreshDataAsync(false);
            _message.Text = "Соединение установлено. Очередь заказов обновлена.";
        }
        catch (Exception ex)
        {
            _connection.Text = "● Нет подключения";
            _connection.Foreground = Brush("#F4C46B");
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
        if (_orders.SelectedItem is not OrderDto order) { _message.Text = "Выбери заказ во вкладке «Активные заказы»."; return; }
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
        if (_orders.SelectedItem is not OrderDto order) { _message.Text = "Выбери заказ во вкладке «Активные заказы»."; return; }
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
            var selectedActiveId = (_orders.SelectedItem as OrderDto)?.Id;
            var selectedHistoryId = (_history.SelectedItem as OrderDto)?.Id;
            var orders = await SendAsync<List<OrderDto>>("/api/orders", HttpMethod.Get);

            var active = orders.Where(o => o.Status != "Completed" && o.Status != "Rejected")
                .OrderByDescending(o => o.CreatedAt).ToList();
            var history = orders.Where(o => o.Status == "Completed" || o.Status == "Rejected")
                .OrderByDescending(o => o.CreatedAt).ToList();

            _orders.ItemsSource = active;
            _history.ItemsSource = history;
            if (selectedActiveId is not null)
                _orders.SelectedItem = active.FirstOrDefault(o => o.Id == selectedActiveId);
            if (selectedHistoryId is not null)
                _history.SelectedItem = history.FirstOrDefault(o => o.Id == selectedHistoryId);

            _activeCount.Text = active.Count.ToString();
            _historyCount.Text = history.Count.ToString();
            _waitingCount.Text = active.Count(o => o.Status == "AwaitingOperator").ToString();

            var events = await SendAsync<List<EventDto>>("/api/events", HttpMethod.Get);
            _events.Text = string.Join(Environment.NewLine,
                events.Select(e => $"[{e.Time:HH:mm:ss}] [{e.Level}] {e.Message}"));
        }
        catch (Exception ex)
        {
            if (showErrors) _message.Text = "Ошибка обновления: " + ex.Message;
            _connection.Text = "● Сервер недоступен или неверный ключ";
            _connection.Foreground = Brush("#F4C46B");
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
        Child = child,
        Background = Brushes.White,
        CornerRadius = new CornerRadius(13),
        Padding = new Thickness(17),
        BorderBrush = Brush("#E3E8F1"),
        BorderThickness = new Thickness(1)
    };

    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text,
        FontSize = 17,
        FontWeight = FontWeights.Bold,
        Foreground = Brush("#1D2C45"),
        Margin = new Thickness(0, 0, 0, 9)
    };

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontSize = 12,
        FontWeight = FontWeights.SemiBold,
        Foreground = Brush("#65748B"),
        Margin = new Thickness(0, 7, 0, 0)
    };

    private static Button Button(string text, bool primary = false) => new()
    {
        Content = text,
        Padding = new Thickness(13, 9, 13, 9),
        Margin = new Thickness(0, 3, 0, 3),
        Background = primary ? Brush("#3269D5") : Brush("#EDF1F7"),
        Foreground = primary ? Brushes.White : Brush("#263852"),
        FontWeight = FontWeights.SemiBold,
        BorderThickness = new Thickness(0),
        Cursor = System.Windows.Input.Cursors.Hand
    };

    private static void StyleField(TextBox box)
    {
        box.Height = 36;
        box.Padding = new Thickness(9, 6, 9, 6);
        box.Margin = new Thickness(0, 5, 0, 8);
        box.BorderBrush = Brush("#DCE3ED");
        box.Background = Brush("#FBFCFE");
    }

    private static SolidColorBrush Brush(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex));

    private static Color Color(string hex) =>
        (Color)ColorConverter.ConvertFromString(hex);

    private sealed class StatusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value?.ToString() switch
            {
                "Created" => "Ожидает покупателя",
                "Retrieving" => "Ищем посылку",
                "AwaitingOperator" => "Проверка сотрудника",
                "ReadyForCustomer" => "Готов к выдаче",
                "Completed" => "Выдан",
                "Rejected" => "Отказ",
                _ => value?.ToString() ?? "—"
            };

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            Binding.DoNothing;
    }
}
