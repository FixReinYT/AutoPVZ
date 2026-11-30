using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using AutoPVZ.Shared;

namespace AutoPVZ.Admin;

public sealed class AdminWindow : Window
{
    private readonly DemoStore _store;
    private readonly string _key;
    private readonly DataGrid _orders = new();
    private readonly TextBox _events = new();
    private readonly TextBox _itemName = new() { Text = "Демо-заказ: наушники" };
    private readonly TextBox _parcelCode = new() { Text = "BOX-2001" };
    private readonly TextBox _cell = new() { Text = "A-02" };
    private readonly ComboBox _payment = new();
    private readonly CheckBox _oversized = new() { Content = "Крупногабаритный заказ" };
    private readonly TextBlock _message = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };

    public AdminWindow(DemoStore store, string key)
    {
        _store = store;
        _key = key;
        Title = "AutoPVZ Admin";
        Width = 1240;
        Height = 800;
        MinWidth = 1000;
        MinHeight = 680;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush("#F2F4F8");
        Content = BuildUi();
        _timer.Tick += (_, _) => RefreshData();
        Loaded += (_, _) => { RefreshData(); _timer.Start(); };
        Closed += (_, _) => _timer.Stop();
    }

    private UIElement BuildUi()
    {
        var root = new DockPanel();
        var header = new Border { Background = Brush("#172238"), Padding = new Thickness(22) };
        var head = new StackPanel();
        head.Children.Add(new TextBlock { Text = "AutoPVZ Admin", FontSize = 27, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        head.Children.Add(new TextBlock { Text = "Сервер запущен · http://0.0.0.0:5080", Margin = new Thickness(0, 4, 0, 0), Foreground = Brush("#C8D2E5") });
        head.Children.Add(new TextBlock { Text = $"Адрес для терминала: http://{GetLanIp()}:5080", Margin = new Thickness(0, 5, 0, 0), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold });
        var keyRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
        keyRow.Children.Add(new TextBlock { Text = $"Ключ подключения: {_key}", Foreground = Brush("#AFC4FF"), FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
        var copy = Button("Копировать ключ");
        copy.Margin = new Thickness(12, 0, 0, 0);
        copy.Click += (_, _) => { try { Clipboard.SetText(_key); _message.Text = "Ключ скопирован."; } catch { _message.Text = "Не удалось скопировать ключ."; } };
        keyRow.Children.Add(copy);
        head.Children.Add(keyRow);
        header.Child = head;
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var body = new Grid { Margin = new Thickness(16) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(350) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var form = new StackPanel();
        form.Children.Add(Heading("Создать тестовый заказ"));
        form.Children.Add(Label("Название товара"));
        StyleField(_itemName);
        form.Children.Add(_itemName);
        form.Children.Add(Label("Штрихкод на коробке"));
        StyleField(_parcelCode);
        form.Children.Add(_parcelCode);
        form.Children.Add(Label("Ячейка / зона хранения"));
        StyleField(_cell);
        form.Children.Add(_cell);
        form.Children.Add(Label("Тип оплаты"));
        _payment.Items.Add("После получения");
        _payment.Items.Add("Предоплата");
        _payment.SelectedIndex = 0;
        _payment.Margin = new Thickness(0, 4, 0, 12);
        form.Children.Add(_payment);
        _oversized.Margin = new Thickness(0, 4, 0, 12);
        form.Children.Add(_oversized);
        var create = Button("Создать заказ");
        create.Background = Brush("#2858D8");
        create.Foreground = Brushes.White;
        create.Click += (_, _) => CreateOrder();
        form.Children.Add(create);
        _message.Margin = new Thickness(0, 12, 0, 0);
        _message.TextWrapping = TextWrapping.Wrap;
        _message.Foreground = Brush("#1D4DB7");
        form.Children.Add(_message);
        form.Children.Add(new TextBlock
        {
            Text = "Демо-коды видны в таблице. Сначала покупатель сканирует APVZ-код, затем сканер на зоне выдачи считывает штрихкод коробки.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("#596579"),
            Margin = new Thickness(0, 18, 0, 0)
        });
        var leftCard = Card(form);
        leftCard.Margin = new Thickness(0, 0, 12, 0);
        body.Children.Add(leftCard);

        var right = new Grid();
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        ConfigureGrid();
        var orderPanel = new DockPanel();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var refresh = Button("Обновить");
        refresh.Click += (_, _) => RefreshData();
        var confirm = Button("Подтвердить посылку");
        confirm.Margin = new Thickness(8, 0, 0, 0);
        confirm.Click += (_, _) => ConfirmSelected();
        var manual = Button("Ручная выдача");
        manual.Margin = new Thickness(8, 0, 0, 0);
        manual.Click += (_, _) => ManualSelected();
        actions.Children.Add(refresh);
        actions.Children.Add(confirm);
        actions.Children.Add(manual);
        DockPanel.SetDock(actions, Dock.Top);
        orderPanel.Children.Add(actions);
        orderPanel.Children.Add(_orders);
        var orderCard = Card(orderPanel);
        Grid.SetRow(orderCard, 0);
        right.Children.Add(orderCard);

        _events.IsReadOnly = true;
        _events.AcceptsReturn = true;
        _events.TextWrapping = TextWrapping.Wrap;
        _events.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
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
        _orders.Columns.Add(new DataGridTextColumn { Header = "Код покупателя", Binding = new Binding(nameof(OrderDto.CustomerCode)), Width = 135 });
        _orders.Columns.Add(new DataGridTextColumn { Header = "Товар", Binding = new Binding(nameof(OrderDto.ItemName)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _orders.Columns.Add(new DataGridTextColumn { Header = "Штрихкод", Binding = new Binding(nameof(OrderDto.ParcelCode)), Width = 115 });
        _orders.Columns.Add(new DataGridTextColumn { Header = "Ячейка", Binding = new Binding(nameof(OrderDto.Cell)), Width = 75 });
        _orders.Columns.Add(new DataGridTextColumn { Header = "Статус", Binding = new Binding(nameof(OrderDto.Status)), Width = 145 });
    }

    private void CreateOrder()
    {
        var result = _store.Create(new CreateOrderRequest(
            _itemName.Text,
            _parcelCode.Text,
            _cell.Text,
            _oversized.IsChecked == true,
            _payment.SelectedItem?.ToString() ?? "После получения"));

        _message.Text = result.Ok && result.Order is not null
            ? $"Заказ создан. Код покупателя: {result.Order.CustomerCode}\nШтрихкод коробки: {result.Order.ParcelCode}"
            : result.Message;
        RefreshData();
    }

    private void ConfirmSelected()
    {
        if (_orders.SelectedItem is not OrderDto order) { _message.Text = "Выберите заказ в таблице."; return; }
        var result = _store.ConfirmByOperator(order.Id);
        _message.Text = result.Message;
        RefreshData();
    }

    private void ManualSelected()
    {
        if (_orders.SelectedItem is not OrderDto order) { _message.Text = "Выберите заказ в таблице."; return; }
        var result = _store.ManualRelease(order.Id);
        _message.Text = result.Message;
        RefreshData();
    }

    private void RefreshData()
    {
        _orders.ItemsSource = _store.GetOrders();
        _events.Text = string.Join(Environment.NewLine, _store.GetEvents().Select(e => $"[{e.Time:HH:mm:ss}] [{e.Level}] {e.Message}"));
    }

    private static Border Card(UIElement child) => new()
    {
        Child = child,
        Background = Brushes.White,
        CornerRadius = new CornerRadius(12),
        Padding = new Thickness(16),
        BorderBrush = Brush("#E0E5EE"),
        BorderThickness = new Thickness(1)
    };

    private static TextBlock Heading(string text) => new()
    {
        Text = text,
        FontSize = 18,
        FontWeight = FontWeights.Bold,
        Foreground = Brush("#172238"),
        Margin = new Thickness(0, 0, 0, 12)
    };

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        Foreground = Brush("#586579"),
        Margin = new Thickness(0, 7, 0, 0)
    };

    private static Button Button(string text) => new()
    {
        Content = text,
        Padding = new Thickness(12, 8, 12, 8),
        Margin = new Thickness(0, 4, 0, 4),
        Background = Brush("#E9EEF8"),
        Foreground = Brush("#172238"),
        BorderThickness = new Thickness(0),
        Cursor = System.Windows.Input.Cursors.Hand
    };

    private static void StyleField(TextBox box)
    {
        box.Height = 34;
        box.Padding = new Thickness(8, 5, 8, 5);
        box.Margin = new Thickness(0, 4, 0, 7);
    }

    private static SolidColorBrush Brush(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex));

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
