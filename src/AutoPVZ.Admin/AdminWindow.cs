using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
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
    private readonly TextBox _itemName = new() { Text = "Беспроводные наушники" };
    private readonly TextBox _parcelCode = new() { Text = "BOX-2001" };
    private readonly TextBox _cell = new() { Text = "A-02" };
    private readonly ComboBox _payment = new();
    private readonly CheckBox _oversized = new() { Content = "Крупногабаритный заказ" };
    private readonly TextBlock _message = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _connection = new() { Text = "● СЕРВЕР НЕ ПОДКЛЮЧЁН" };
    private readonly TextBlock _activeCount = new() { Text = "0" };
    private readonly TextBlock _historyCount = new() { Text = "0" };
    private readonly TextBlock _waitingCount = new() { Text = "0" };
    private readonly TextBlock _readyCount = new() { Text = "0" };
    private readonly TextBlock _warehouseInfo = new() { TextWrapping = TextWrapping.Wrap };
    private readonly WrapPanel _warehouseGrid = new();
    private readonly TabControl _tabs = new();
    private readonly TabItem _ordersTab = new() { Header = "Очередь заказов" };
    private readonly TabItem _warehouseTab = new() { Header = "Карта склада" };
    private readonly TabItem _historyTab = new() { Header = "История" };
    private readonly TabItem _activityTab = new() { Header = "События" };
    private readonly System.Windows.Threading.DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private List<OrderDto> _allOrders = new();
    private string? _statusFilter;
    private string? _cellFilter;
    private bool _refreshBusy;

    public AdminWindow()
    {
        Title = "AutoPVZ Neo — Центр управления";
        Width = 1460;
        Height = 940;
        MinWidth = 1120;
        MinHeight = 760;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush("#0B1220");
        FontFamily = new FontFamily("Segoe UI");
        Content = BuildUi();
        _timer.Tick += async (_, _) => await RefreshDataAsync(false);
        Closed += (_, _) => { _timer.Stop(); _http.Dispose(); };
    }

    private UIElement BuildUi()
    {
        var root = new DockPanel { LastChildFill = true };
        var header = new Border
        {
            Background = new LinearGradientBrush(Color("#111D33"), Color("#172C4D"), 0),
            Padding = new Thickness(25, 18, 25, 18),
            BorderBrush = Brush("#29456D"),
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var brand = new StackPanel();
        brand.Children.Add(new TextBlock { Text = "AutoPVZ", FontSize = 29, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        brand.Children.Add(new TextBlock { Text = "NEO CONTROL CENTER  /  УПРАВЛЕНИЕ ПУНКТОМ ВЫДАЧИ", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brush("#8DA8CC"), Margin = new Thickness(1, 3, 0, 0) });
        headerGrid.Children.Add(brand);
        _connection.Foreground = Brush("#F6C76D");
        _connection.FontSize = 12;
        _connection.FontWeight = FontWeights.Bold;
        _connection.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_connection, 1);
        headerGrid.Children.Add(_connection);
        header.Child = headerGrid;
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var body = new Grid { Margin = new Thickness(18) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var side = new StackPanel();
        side.Children.Add(BuildConnectionCard());
        side.Children.Add(BuildCreateCard());
        var sideScroll = new ScrollViewer
        {
            Content = side,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Grid.SetColumn(sideScroll, 0);
        body.Children.Add(sideScroll);

        var main = new Grid { Margin = new Thickness(15, 0, 0, 0) };
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(126) });

        var metrics = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 12) };
        metrics.Children.Add(MetricCard("АКТИВНЫЕ", _activeCount, "#3F83F8", "Все заказы в работе", () => SetFilter(null, null)));
        metrics.Children.Add(MetricCard("ЖДУТ ПРОВЕРКИ", _waitingCount, "#E8A23B", "Требуют оператора", () => SetFilter("AwaitingOperator", null)));
        metrics.Children.Add(MetricCard("ГОТОВЫ К ВЫДАЧЕ", _readyCount, "#26B783", "Можно отдать покупателю", () => SetFilter("ReadyForCustomer", null)));
        metrics.Children.Add(MetricCard("ЗАВЕРШЕНО", _historyCount, "#8A72E8", "Открыть историю", () => _tabs.SelectedItem = _historyTab));
        Grid.SetRow(metrics, 0);
        main.Children.Add(metrics);

        ConfigureGrid(_orders);
        ConfigureGrid(_history);
        _ordersTab.Content = BuildOrdersPage();
        _warehouseTab.Content = BuildWarehousePage();
        _historyTab.Content = _history;
        _activityTab.Content = BuildActivityPage();
        _tabs.Items.Add(_ordersTab);
        _tabs.Items.Add(_warehouseTab);
        _tabs.Items.Add(_historyTab);
        _tabs.Items.Add(_activityTab);
        _tabs.Background = Brush("#111B2D");
        _tabs.BorderBrush = Brush("#253752");
        _tabs.Foreground = Brush("#DCE7F7");
        Grid.SetRow(_tabs, 1);
        main.Children.Add(_tabs);

        var footer = new Border
        {
            Background = Brush("#111B2D"),
            BorderBrush = Brush("#263A58"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 12, 0, 0)
        };
        var footerGrid = new Grid();
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var pulse = new Ellipse { Width = 9, Height = 9, Fill = Brush("#35D49A"), Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
        footerGrid.Children.Add(pulse);
        var footerText = new TextBlock
        {
            Text = "СИСТЕМА ГОТОВА  ·  Выбери карточку сверху, ячейку склада или заказ — интерфейс реагирует на действия",
            Foreground = Brush("#A9BBD4"),
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(footerText, 1);
        footerGrid.Children.Add(footerText);
        footer.Child = footerGrid;
        Grid.SetRow(footer, 2);
        main.Children.Add(footer);

        Grid.SetColumn(main, 1);
        body.Children.Add(main);
        root.Children.Add(body);
        return root;
    }

    private UIElement BuildConnectionCard()
    {
        var panel = new StackPanel();
        panel.Children.Add(SectionTitle("СЕТЬ И ПОДКЛЮЧЕНИЕ"));
        panel.Children.Add(Label("Адрес сервера"));
        StyleField(_apiUrl);
        panel.Children.Add(_apiUrl);
        panel.Children.Add(Label("Ключ доступа"));
        StyleField(_key);
        panel.Children.Add(_key);
        var connect = ActionButton("ПОДКЛЮЧИТЬСЯ", "#2563EB", "#397BFF");
        connect.HorizontalAlignment = HorizontalAlignment.Stretch;
        connect.Click += async (_, _) => await ConnectAsync();
        panel.Children.Add(connect);
        var card = Card(panel);
        return card;
    }

    private UIElement BuildCreateCard()
    {
        var panel = new StackPanel();
        panel.Children.Add(SectionTitle("НОВЫЙ ЗАКАЗ"));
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
        _payment.Margin = new Thickness(0, 5, 0, 11);
        panel.Children.Add(_payment);
        _oversized.Margin = new Thickness(0, 2, 0, 12);
        _oversized.Foreground = Brush("#CBD7E8");
        panel.Children.Add(_oversized);
        var create = ActionButton("＋  СОЗДАТЬ ЗАКАЗ", "#147D64", "#1BA783");
        create.HorizontalAlignment = HorizontalAlignment.Stretch;
        create.Click += async (_, _) => await CreateOrderAsync();
        panel.Children.Add(create);
        var demo = ActionButton("▶  БЫСТРЫЙ ДЕМО-ПРОХОД", "#5737B7", "#7654D8");
        demo.Margin = new Thickness(0, 8, 0, 0);
        demo.HorizontalAlignment = HorizontalAlignment.Stretch;
        demo.Click += async (_, _) => await RunQuickDemoAsync();
        panel.Children.Add(demo);
        _message.Margin = new Thickness(0, 12, 0, 0);
        _message.Foreground = Brush("#83B6FF");
        _message.FontWeight = FontWeights.SemiBold;
        panel.Children.Add(_message);
        panel.Children.Add(new TextBlock
        {
            Text = "Демо-проход последовательно проверяет код покупателя, штрихкод, подтверждение оператора и завершение выдачи. Реальных платежей нет.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("#8294AE"),
            FontSize = 11,
            Margin = new Thickness(0, 13, 0, 0)
        });
        var card = Card(panel);
        card.Margin = new Thickness(0, 13, 0, 0);
        return card;
    }

    private UIElement BuildOrdersPage()
    {
        var panel = new DockPanel();
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        var refresh = ActionButton("↻  ОБНОВИТЬ", "#243B5D", "#31547F");
        refresh.Click += async (_, _) => await RefreshDataAsync(true);
        var confirm = ActionButton("✓  ПОДТВЕРДИТЬ ПОСЫЛКУ", "#167A5B", "#1CA77A");
        confirm.Margin = new Thickness(8, 0, 0, 0);
        confirm.Click += async (_, _) => await ConfirmSelectedAsync();
        var manual = ActionButton("РУЧНАЯ ВЫДАЧА", "#8A4B24", "#B66A36");
        manual.Margin = new Thickness(8, 0, 0, 0);
        manual.Click += async (_, _) => await ManualSelectedAsync();
        var clear = ActionButton("СБРОСИТЬ ФИЛЬТР", "#243B5D", "#31547F");
        clear.Margin = new Thickness(8, 0, 0, 0);
        clear.Click += (_, _) => SetFilter(null, null);
        toolbar.Children.Add(refresh);
        toolbar.Children.Add(confirm);
        toolbar.Children.Add(manual);
        toolbar.Children.Add(clear);
        DockPanel.SetDock(toolbar, Dock.Top);
        panel.Children.Add(toolbar);
        panel.Children.Add(_orders);
        return DarkPanel(panel);
    }

    private UIElement BuildWarehousePage()
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = "ИНТЕРАКТИВНАЯ КАРТА ЯЧЕЕК",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            Margin = new Thickness(0, 0, 0, 7)
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Нажми на любую ячейку: свободные, занятые и ожидающие выдачи ячейки подсвечиваются разными цветами.",
            Foreground = Brush("#9FB2CC"),
            FontSize = 11,
            Margin = new Thickness(0, 0, 0, 13)
        });
        _warehouseGrid.Margin = new Thickness(0, 0, 0, 12);
        panel.Children.Add(_warehouseGrid);
        _warehouseInfo.Foreground = Brush("#C6D5E8");
        _warehouseInfo.FontSize = 12;
        _warehouseInfo.Text = "Выбери ячейку склада.";
        panel.Children.Add(_warehouseInfo);
        return DarkPanel(panel);
    }

    private UIElement BuildActivityPage()
    {
        _events.Background = Brush("#0D1727");
        _events.Foreground = Brush("#B8D0EE");
        _events.BorderThickness = new Thickness(0);
        _events.FontFamily = new FontFamily("Consolas");
        _events.FontSize = 12;
        return _events;
    }

    private Button MetricCard(string caption, TextBlock value, string accent, string hint, Action action)
    {
        var content = new StackPanel();
        var top = new DockPanel();
        var label = new TextBlock { Text = caption, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brush("#9FB1C9") };
        top.Children.Add(label);
        var dot = new Ellipse { Width = 8, Height = 8, Fill = Brush(accent), Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(dot, Dock.Right);
        top.Children.Add(dot);
        content.Children.Add(top);
        value.FontSize = 27;
        value.FontWeight = FontWeights.Bold;
        value.Foreground = Brushes.White;
        value.Margin = new Thickness(0, 3, 0, 0);
        content.Children.Add(value);
        content.Children.Add(new TextBlock { Text = hint, FontSize = 10, Foreground = Brush("#8296B2"), Margin = new Thickness(0, 1, 0, 0) });
        var button = new Button
        {
            Content = content,
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 9, 0),
            Background = Brush("#17263C"),
            BorderBrush = Brush("#2A4262"),
            BorderThickness = new Thickness(1),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Cursor = Cursors.Hand
        };
        AddHover(button, "#1E3452", "#29466D");
        button.Click += (_, _) => action();
        return button;
    }

    private void ConfigureGrid(DataGrid grid)
    {
        grid.AutoGenerateColumns = false;
        grid.IsReadOnly = true;
        grid.CanUserAddRows = false;
        grid.SelectionMode = DataGridSelectionMode.Single;
        grid.HeadersVisibility = DataGridHeadersVisibility.Column;
        grid.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal;
        grid.HorizontalGridLinesBrush = Brush("#263B57");
        grid.RowBackground = Brush("#15243A");
        grid.AlternatingRowBackground = Brush("#192B43");
        grid.Background = Brush("#101C2E");
        grid.Foreground = Brush("#E2EBF7");
        grid.BorderThickness = new Thickness(0);
        grid.RowHeight = 43;
        grid.FontSize = 12;
        grid.ColumnHeaderHeight = 39;

        var headerStyle = new Style(typeof(DataGridColumnHeader));
        headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#203653")));
        headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#C8D8ED")));
        headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 5, 9, 5)));
        grid.ColumnHeaderStyle = headerStyle;

        var rowStyle = new Style(typeof(DataGridRow));
        rowStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(4)));
        rowStyle.Triggers.Add(new DataTrigger { Binding = new Binding(nameof(OrderDto.Status)), Value = "AwaitingOperator", Setters = { new Setter(Control.BackgroundProperty, Brush("#493719")) } });
        rowStyle.Triggers.Add(new DataTrigger { Binding = new Binding(nameof(OrderDto.Status)), Value = "ReadyForCustomer", Setters = { new Setter(Control.BackgroundProperty, Brush("#164333")) } });
        grid.RowStyle = rowStyle;

        grid.Columns.Add(new DataGridTextColumn { Header = "КОД ПОКУПАТЕЛЯ", Binding = new Binding(nameof(OrderDto.CustomerCode)), Width = 145 });
        grid.Columns.Add(new DataGridTextColumn { Header = "ТОВАР", Binding = new Binding(nameof(OrderDto.ItemName)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        grid.Columns.Add(new DataGridTextColumn { Header = "ЯЧЕЙКА", Binding = new Binding(nameof(OrderDto.Cell)), Width = 75 });
        grid.Columns.Add(new DataGridTextColumn { Header = "ОПЛАТА", Binding = new Binding(nameof(OrderDto.PaymentType)), Width = 115 });
        grid.Columns.Add(new DataGridTextColumn { Header = "СТАТУС", Binding = new Binding(nameof(OrderDto.Status)) { Converter = new StatusConverter() }, Width = 160 });
        grid.Columns.Add(new DataGridTextColumn { Header = "СОЗДАН", Binding = new Binding(nameof(OrderDto.CreatedAt)) { StringFormat = "dd.MM HH:mm" }, Width = 105 });
        grid.MouseDoubleClick += (_, _) =>
        {
            if (grid.SelectedItem is OrderDto order)
                MessageBox.Show($"Заказ: {order.ItemName}\nКод: {order.CustomerCode}\nШтрихкод: {order.ParcelCode}\nЯчейка: {order.Cell}\nСтатус: {StatusName(order.Status)}\n\n{order.Note}",
                    "Карточка заказа", MessageBoxButton.OK, MessageBoxImage.Information);
        };
    }

    private async Task ConnectAsync()
    {
        if (string.IsNullOrWhiteSpace(_key.Text)) { _message.Text = "Вставь ключ из окна AutoPVZ Server."; return; }
        try
        {
            using var health = await _http.GetAsync(BaseUrl() + "/api/health");
            health.EnsureSuccessStatusCode();
            await SendAsync<List<OrderDto>>("/api/orders", HttpMethod.Get);
            _connection.Text = "● СЕРВЕР ПОДКЛЮЧЁН";
            _connection.Foreground = Brush("#5CE0AE");
            _timer.Start();
            await RefreshDataAsync(false);
            _message.Text = "Связь установлена. Центр управления онлайн.";
        }
        catch (Exception ex)
        {
            _connection.Text = "● НЕТ ПОДКЛЮЧЕНИЯ";
            _connection.Foreground = Brush("#F6C76D");
            _message.Text = "Ошибка подключения: " + ex.Message;
        }
    }

    private async Task CreateOrderAsync()
    {
        try
        {
            var result = await SendAsync<ApiMessage>("/api/orders", HttpMethod.Post,
                new CreateOrderRequest(_itemName.Text, _parcelCode.Text, _cell.Text, _oversized.IsChecked == true,
                    _payment.SelectedItem?.ToString() ?? "После получения"));
            _message.Text = result.Order is null ? result.Message :
                $"✓ Заказ создан\nКод покупателя: {result.Order.CustomerCode}\nШтрихкод: {result.Order.ParcelCode}";
            await RefreshDataAsync(false);
            if (result.Order is not null)
            {
                _statusFilter = null;
                _cellFilter = null;
                _tabs.SelectedItem = _ordersTab;
                _orders.SelectedItem = _allOrders.FirstOrDefault(o => o.Id == result.Order.Id);
            }
        }
        catch (Exception ex) { _message.Text = "Не удалось создать заказ: " + ex.Message; }
    }

    private async Task RunQuickDemoAsync()
    {
        var order = _orders.SelectedItem as OrderDto;
        if (order is null)
        {
            _message.Text = "Сначала выбери заказ в очереди. Можно создать новый демо-заказ.";
            _tabs.SelectedItem = _ordersTab;
            return;
        }

        try
        {
            _message.Text = "▶ Запускаю тестовый сценарий...";
            if (order.Status == "Created")
            {
                var scan = await SendAsync<ApiMessage>("/api/terminal/customer-scan", HttpMethod.Post, new ScanRequest(order.CustomerCode));
                if (!scan.Ok) throw new InvalidOperationException(scan.Message);
                order = scan.Order!;
                _message.Text = "01/04 · Код покупателя принят";
            }
            if (order.Status == "Retrieving")
            {
                var scan = await SendAsync<ApiMessage>("/api/terminal/parcel-scan", HttpMethod.Post, new ParcelScanRequest(order.Id, order.ParcelCode));
                if (!scan.Ok) throw new InvalidOperationException(scan.Message);
                order = scan.Order!;
                _message.Text = "02/04 · Штрихкод посылки совпал";
            }
            if (order.Status == "AwaitingOperator")
            {
                var confirm = await SendAsync<ApiMessage>($"/api/orders/{order.Id}/operator-confirm", HttpMethod.Post);
                if (!confirm.Ok) throw new InvalidOperationException(confirm.Message);
                order = confirm.Order!;
                _message.Text = "03/04 · Оператор подтвердил товар";
            }
            if (order.Status == "ReadyForCustomer")
            {
                var complete = await SendAsync<ApiMessage>($"/api/orders/{order.Id}/complete", HttpMethod.Post);
                if (!complete.Ok) throw new InvalidOperationException(complete.Message);
                _message.Text = "04/04 · ✓ ТЕСТОВАЯ ВЫДАЧА ЗАВЕРШЕНА";
            }
            else if (order.Status == "Completed")
            {
                _message.Text = "Этот заказ уже завершён.";
            }
            else if (order.Status == "Rejected")
            {
                _message.Text = "Этот заказ уже отменён. Выбери другой.";
            }
            await RefreshDataAsync(false);
        }
        catch (Exception ex) { _message.Text = "Сценарий остановлен: " + ex.Message; }
    }

    private async Task ConfirmSelectedAsync()
    {
        if (_orders.SelectedItem is not OrderDto order) { _message.Text = "Выбери заказ в очереди."; return; }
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
        if (_orders.SelectedItem is not OrderDto order) { _message.Text = "Выбери заказ в очереди."; return; }
        var answer = MessageBox.Show("Ручная выдача разрешена только после физической проверки товара. Продолжить?",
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
            _allOrders = orders;
            var active = orders.Where(o => o.Status is not ("Completed" or "Rejected")).ToList();
            var history = orders.Where(o => o.Status is "Completed" or "Rejected").ToList();
            _activeCount.Text = active.Count.ToString();
            _historyCount.Text = history.Count.ToString();
            _waitingCount.Text = active.Count(o => o.Status == "AwaitingOperator").ToString();
            _readyCount.Text = active.Count(o => o.Status == "ReadyForCustomer").ToString();
            _history.ItemsSource = history.OrderByDescending(o => o.CreatedAt).ToList();
            ApplyFilters();
            RenderWarehouse(active);

            var events = await SendAsync<List<EventDto>>("/api/events", HttpMethod.Get);
            _events.Text = string.Join(Environment.NewLine, events.Select(e => $"[{e.Time:HH:mm:ss}] [{e.Level}] {e.Message}"));
        }
        catch (Exception ex)
        {
            if (showErrors) _message.Text = "Ошибка обновления: " + ex.Message;
            _connection.Text = "● СЕРВЕР НЕДОСТУПЕН";
            _connection.Foreground = Brush("#F6C76D");
        }
        finally { _refreshBusy = false; }
    }

    private void ApplyFilters()
    {
        IEnumerable<OrderDto> query = _allOrders.Where(o => o.Status is not ("Completed" or "Rejected"));
        if (!string.IsNullOrWhiteSpace(_statusFilter)) query = query.Where(o => o.Status == _statusFilter);
        if (!string.IsNullOrWhiteSpace(_cellFilter)) query = query.Where(o => string.Equals(o.Cell, _cellFilter, StringComparison.OrdinalIgnoreCase));
        _orders.ItemsSource = query.OrderByDescending(o => o.CreatedAt).ToList();
    }

    private void SetFilter(string? status, string? cell)
    {
        _statusFilter = status;
        _cellFilter = cell;
        _tabs.SelectedItem = _ordersTab;
        ApplyFilters();
        _message.Text = cell is not null ? $"Фильтр склада: ячейка {cell}" :
            status is not null ? $"Фильтр статуса: {StatusName(status)}" : "Показаны все активные заказы.";
    }

    private void RenderWarehouse(List<OrderDto> active)
    {
        _warehouseGrid.Children.Clear();
        foreach (var row in new[] { "A", "B", "C", "D" })
        for (var number = 1; number <= 4; number++)
        {
            var cell = $"{row}-{number:00}";
            var inCell = active.Where(o => string.Equals(o.Cell, cell, StringComparison.OrdinalIgnoreCase)).ToList();
            var occupied = inCell.Count > 0;
            var waiting = inCell.Any(o => o.Status == "AwaitingOperator");
            var color = waiting ? "#7C4D19" : occupied ? "#164D48" : "#1A2B43";
            var button = new Button
            {
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = cell, FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center },
                        new TextBlock { Text = occupied ? $"{inCell.Count} заказ(а)" : "СВОБОДНА", FontSize = 10, Foreground = Brush("#C2D1E5"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) }
                    }
                },
                Width = 132,
                Height = 76,
                Margin = new Thickness(0, 0, 10, 10),
                Background = Brush(color),
                BorderBrush = Brush(waiting ? "#E6A13A" : occupied ? "#278D7D" : "#2B405D"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            AddHover(button, waiting ? "#956126" : occupied ? "#1C655D" : "#29415F", "#8BB8E8");
            button.Click += (_, _) =>
            {
                _warehouseInfo.Text = occupied
                    ? $"Ячейка {cell}: {inCell.Count} активных заказ(а).\n" + string.Join("\n", inCell.Select(o => $"{o.CustomerCode} · {o.ItemName} · {StatusName(o.Status)}"))
                    : $"Ячейка {cell} свободна. Активных заказов нет.";
                _statusFilter = null;
                _cellFilter = cell;
                ApplyFilters();
                _message.Text = occupied
                    ? $"Выбрана ячейка {cell}. Перейди во вкладку «Очередь заказов», чтобы увидеть её заказы."
                    : $"Ячейка {cell} свободна.";
            };
            _warehouseGrid.Children.Add(button);
        }
    }

    private string BaseUrl()
    {
        var value = _apiUrl.Text.Trim().TrimEnd('/');
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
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
        return JsonSerializer.Deserialize<T>(body, _json) ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
    }

    private static Border Card(UIElement child) => new()
    {
        Child = child, Background = Brush("#142239"), CornerRadius = new CornerRadius(14),
        Padding = new Thickness(16), BorderBrush = Brush("#2A405F"), BorderThickness = new Thickness(1)
    };

    private static Border DarkPanel(UIElement child) => new()
    {
        Child = child, Background = Brush("#111D30"), CornerRadius = new CornerRadius(14),
        Padding = new Thickness(15), BorderBrush = Brush("#263B59"), BorderThickness = new Thickness(1)
    };

    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brush("#9DB5D4"),
        Margin = new Thickness(0, 0, 0, 9)
    };

    private static TextBlock Label(string text) => new()
    {
        Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold,
        Foreground = Brush("#9DB0C9"), Margin = new Thickness(0, 7, 0, 0)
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
        AddHover(button, hover, hover);
        return button;
    }

    private static void AddHover(Button button, string hoverBackground, string pressedBackground)
    {
        var normalBackground = button.Background;
        var normalForeground = button.Foreground;
        var normalBorder = button.BorderBrush;
        var normalBorderThickness = button.BorderThickness;
        var normalPadding = button.Padding;
        var normalFontWeight = button.FontWeight;
        button.ClearValue(Control.BackgroundProperty);
        button.ClearValue(Control.ForegroundProperty);
        button.ClearValue(Control.BorderBrushProperty);
        button.ClearValue(Control.BorderThicknessProperty);
        button.ClearValue(Control.PaddingProperty);
        button.ClearValue(Control.FontWeightProperty);
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, normalBackground));
        style.Setters.Add(new Setter(Control.ForegroundProperty, normalForeground));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, normalBorder));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, normalBorderThickness));
        style.Setters.Add(new Setter(Control.PaddingProperty, normalPadding));
        style.Setters.Add(new Setter(Control.FontWeightProperty, normalFontWeight));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        style.Triggers.Add(new Trigger
        {
            Property = Button.IsMouseOverProperty, Value = true,
            Setters = { new Setter(Control.BackgroundProperty, Brush(hoverBackground)) }
        });
        style.Triggers.Add(new Trigger
        {
            Property = Button.IsPressedProperty, Value = true,
            Setters = { new Setter(Control.BackgroundProperty, Brush(pressedBackground)), new Setter(UIElement.OpacityProperty, 0.82) }
        });
        button.Style = style;
    }

    private static void StyleField(TextBox box)
    {
        box.Height = 35; box.Padding = new Thickness(9, 6, 9, 6);
        box.Margin = new Thickness(0, 5, 0, 8);
        box.BorderBrush = Brush("#344B6A"); box.Background = Brush("#0D192A");
        box.Foreground = Brush("#E5EEF9"); box.CaretBrush = Brushes.White;
    }

    private static string StatusName(string status) => status switch
    {
        "Created" => "Ожидает покупателя",
        "Retrieving" => "Ищем посылку",
        "AwaitingOperator" => "Проверка сотрудника",
        "ReadyForCustomer" => "Готов к выдаче",
        "Completed" => "Выдан",
        "Rejected" => "Отказ",
        _ => status
    };

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    private static Color Color(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private sealed class StatusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value?.ToString() is { } status ? StatusName(status) : "—";
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
