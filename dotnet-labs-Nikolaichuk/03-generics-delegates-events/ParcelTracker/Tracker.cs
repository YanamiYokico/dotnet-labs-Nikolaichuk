namespace ParcelTracker;

// Узагальнений трекер відправлень. Обмеження where T : IShipment дозволяє
// звертатися до TrackingNumber, WeightKg і Status без приведення типів
public class Tracker<T> where T : IShipment
{
    public const decimal DefaultRatePerKg = 40m;

    private readonly List<T> _items = new();

    // Необов'язкове правило: null означає стандартний тариф WeightKg * 40
    private Func<T, decimal>? _tariff;

    public event EventHandler<StatusChangedEventArgs<T>>? StatusChanged;

    public int Count => _items.Count;

    public void Add(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Find(item.TrackingNumber) is not null)
        {
            throw new ArgumentException($"Посилка {item.TrackingNumber} вже є в трекері.");
        }

        _items.Add(item);
    }

    // Пошук за номером без урахування регістру (предикат — лямбда)
    public T? Find(string trackingNumber) =>
        _items.Find(item => string.Equals(item.TrackingNumber, trackingNumber.Trim(),
                                          StringComparison.OrdinalIgnoreCase));

    // Переводить посилку на наступний статус; false — посилки немає або вона вже отримана
    public bool AdvanceStatus(string trackingNumber)
    {
        T? item = Find(trackingNumber);
        if (item is null || item.Status == ShipmentStatus.Received)
        {
            return false;
        }

        ShipmentStatus oldStatus = item.Status;
        item.Status = (ShipmentStatus)((int)item.Status + 1);
        OnStatusChanged(new StatusChangedEventArgs<T>(item, oldStatus, item.Status));
        return true;
    }

    public decimal GetCost(T item) => _tariff?.Invoke(item) ?? item.WeightKg * DefaultRatePerKg;

    public void ForEach(Action<T> action)
    {
        foreach (T item in _items)
        {
            action(item);
        }
    }

    // Зміна тарифу не потребує зміни коду Tracker<T>: поведінку передають делегатом
    public void SetTariff(Func<T, decimal>? tariff) => _tariff = tariff;

    protected virtual void OnStatusChanged(StatusChangedEventArgs<T> e) =>
        StatusChanged?.Invoke(this, e);
}
