using System.Security.Cryptography;
using System.Text.Json;

namespace AutoPVZ.Shared;

public sealed class DemoStore
{
    private readonly object _gate = new();
    private readonly string _filePath;
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private StoreState _state;

    public DemoStore()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoPVZ");
        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "state.json");

        try
        {
            _state = File.Exists(_filePath)
                ? JsonSerializer.Deserialize<StoreState>(File.ReadAllText(_filePath), _json) ?? new StoreState()
                : new StoreState();
        }
        catch
        {
            _state = new StoreState();
        }

        if (_state.Orders.Count == 0)
        {
            Create(new CreateOrderRequest("Демо-заказ: наушники", "BOX-1001", "A-01", false, "После получения"));
        }
    }

    public IReadOnlyList<OrderDto> GetOrders()
    {
        lock (_gate) return _state.Orders.OrderByDescending(x => x.CreatedAt).ToList();
    }

    public OrderDto? GetLatestOrder()
    {
        lock (_gate)
        {
            var waiting = _state.Orders
                .Where(x => x.Status == "Created")
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefault();

            if (waiting is not null) return waiting;

            var demo = Create(new CreateOrderRequest(
                "Демо-заказ: беспроводные наушники",
                $"BOX-{RandomNumberGenerator.GetInt32(2000, 9999)}",
                "A-01",
                false,
                "После получения"));

            return demo.Order;
        }
    }

    public IReadOnlyList<EventDto> GetEvents()
    {
        lock (_gate) return _state.Events.OrderByDescending(x => x.Time).Take(150).ToList();
    }

    public OrderDto? GetOrder(string id)
    {
        lock (_gate) return _state.Orders.FirstOrDefault(x => x.Id == id);
    }

    public ApiMessage Create(CreateOrderRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ItemName) || request.ItemName.Length > 160)
            return new(false, "Укажите название товара (до 160 символов).");
        if (string.IsNullOrWhiteSpace(request.ParcelCode) || request.ParcelCode.Length > 80)
            return new(false, "Укажите штрихкод посылки (до 80 символов).");

        lock (_gate)
        {
            string customerCode;
            do
            {
                customerCode = $"APVZ-{RandomNumberGenerator.GetInt32(100000, 999999)}";
            }
            while (_state.Orders.Any(x => x.CustomerCode == customerCode));

            var order = new OrderDto(
                Guid.NewGuid().ToString("N"),
                customerCode,
                request.ParcelCode.Trim(),
                request.ItemName.Trim(),
                string.IsNullOrWhiteSpace(request.Cell) ? "A-01" : request.Cell.Trim(),
                request.IsOversized,
                string.IsNullOrWhiteSpace(request.PaymentType) ? "После получения" : request.PaymentType,
                "Created",
                DateTimeOffset.Now,
                "Ожидает покупателя");

            _state.Orders.Add(order);
            AddEventUnsafe("INFO", $"Создан заказ {order.CustomerCode}: {order.ItemName}");
            SaveUnsafe();
            return new(true, "Тестовый заказ создан.", order);
        }
    }

    public ApiMessage ScanCustomer(string code)
    {
        lock (_gate)
        {
            var order = _state.Orders.FirstOrDefault(x =>
                string.Equals(x.CustomerCode, code?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (order is null) return new(false, "Заказ с таким кодом не найден.");
            if (order.Status != "Created") return new(false, $"Заказ уже находится в статусе: {order.Status}.", order);

            var updated = order with
            {
                Status = "Retrieving",
                Note = order.IsOversized
                    ? "Крупногабаритный заказ: требуется специальная зона выдачи."
                    : "Команда на оборудование отправлена (симуляция)."
            };
            ReplaceUnsafe(updated);
            AddEventUnsafe("INFO", $"Покупатель отсканировал {order.CustomerCode}. Запрошена выдача {order.ParcelCode}.");
            if (order.IsOversized) AddEventUnsafe("WARN", $"Заказ {order.CustomerCode} крупногабаритный: требуется контроль оператора.");
            SaveUnsafe();
            return new(true, "Код покупателя принят. Система ищет посылку.", updated);
        }
    }

    public ApiMessage ScanParcel(ParcelScanRequest request)
    {
        lock (_gate)
        {
            var order = _state.Orders.FirstOrDefault(x => x.Id == request.OrderId);
            if (order is null) return new(false, "Заказ не найден.");
            if (order.Status != "Retrieving") return new(false, $"Нельзя проверить посылку в статусе {order.Status}.", order);

            if (!string.Equals(order.ParcelCode, request.Code?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                var mismatch = order with { Note = "Штрихкод не совпал. Повторите сканирование; оператор уведомлён." };
                ReplaceUnsafe(mismatch);
                AddEventUnsafe("ERROR", $"Несовпадение маркировки для {order.CustomerCode}. Ожидался {order.ParcelCode}, считан {request.Code}.");
                SaveUnsafe();
                return new(false, "Штрихкод не совпадает с заказом. Посылка не выдана.", mismatch);
            }

            var updated = order with
            {
                Status = "AwaitingOperator",
                Note = "Маркировка совпала. Ожидается подтверждение сотрудника."
            };
            ReplaceUnsafe(updated);
            AddEventUnsafe("INFO", $"Маркировка {order.ParcelCode} совпала. Требуется подтверждение оператора.");
            SaveUnsafe();
            return new(true, "Посылка найдена. Ожидается проверка сотрудника.", updated);
        }
    }

    public ApiMessage ConfirmByOperator(string id)
    {
        lock (_gate)
        {
            var order = _state.Orders.FirstOrDefault(x => x.Id == id);
            if (order is null) return new(false, "Заказ не найден.");
            if (order.Status != "AwaitingOperator") return new(false, "Сначала должна совпасть маркировка посылки.", order);

            var updated = order with { Status = "ReadyForCustomer", Note = "Сотрудник подтвердил правильность посылки." };
            ReplaceUnsafe(updated);
            AddEventUnsafe("INFO", $"Оператор подтвердил посылку для {order.CustomerCode}.");
            SaveUnsafe();
            return new(true, "Проверка подтверждена. Можно выдавать покупателю.", updated);
        }
    }

    public ApiMessage ManualRelease(string id)
    {
        lock (_gate)
        {
            var order = _state.Orders.FirstOrDefault(x => x.Id == id);
            if (order is null) return new(false, "Заказ не найден.");
            if (order.Status is "Completed" or "Rejected") return new(false, "Заказ уже закрыт.", order);

            var updated = order with { Status = "ReadyForCustomer", Note = "Ручная выдача: сотрудник подтвердил товар визуально." };
            ReplaceUnsafe(updated);
            AddEventUnsafe("WARN", $"Для {order.CustomerCode} включена ручная выдача оператором.");
            SaveUnsafe();
            return new(true, "Ручная выдача разрешена. Сотрудник отвечает за физическую проверку.", updated);
        }
    }

    public ApiMessage Complete(string id)
    {
        lock (_gate)
        {
            var order = _state.Orders.FirstOrDefault(x => x.Id == id);
            if (order is null) return new(false, "Заказ не найден.");
            if (order.Status != "ReadyForCustomer") return new(false, "Заказ ещё не подтверждён сотрудником.", order);

            var updated = order with { Status = "Completed", Note = "Получение завершено. Платёж в демо не проводится." };
            ReplaceUnsafe(updated);
            AddEventUnsafe("INFO", $"Заказ {order.CustomerCode} выдан. Платёж не проводился (демо).");
            SaveUnsafe();
            return new(true, "Заказ отмечен как полученный. Это демонстрация, реальные деньги не списывались.", updated);
        }
    }

    public ApiMessage Reject(string id)
    {
        lock (_gate)
        {
            var order = _state.Orders.FirstOrDefault(x => x.Id == id);
            if (order is null) return new(false, "Заказ не найден.");
            if (order.Status != "ReadyForCustomer") return new(false, "Сначала сотрудник должен подтвердить посылку.", order);

            var updated = order with { Status = "Rejected", Note = "Покупатель отказался. Требуется обработка возврата сотрудником." };
            ReplaceUnsafe(updated);
            AddEventUnsafe("WARN", $"Покупатель отказался от заказа {order.CustomerCode}. Требуется обработка возврата.");
            SaveUnsafe();
            return new(true, "Отказ зарегистрирован. Физический возврат должен обработать сотрудник.", updated);
        }
    }

    private void ReplaceUnsafe(OrderDto order)
    {
        var index = _state.Orders.FindIndex(x => x.Id == order.Id);
        if (index >= 0) _state.Orders[index] = order;
    }

    private void AddEventUnsafe(string level, string message)
    {
        _state.Events.Add(new EventDto(DateTimeOffset.Now, level, message));
        if (_state.Events.Count > 500) _state.Events.RemoveRange(0, _state.Events.Count - 500);
    }

    private void SaveUnsafe()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllText(_filePath, JsonSerializer.Serialize(_state, _json));
    }
}
