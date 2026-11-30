namespace ParcelTracker;

public class Parcel : IShipment
{
    private string _trackingNumber = "";
    private string _recipient = "";
    private decimal _weightKg;

    public string TrackingNumber
    {
        get => _trackingNumber;
        private set => _trackingNumber = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Номер посилки не може бути порожнім.")
            : value.Trim().ToUpperInvariant();
    }

    public string Recipient
    {
        get => _recipient;
        private set => _recipient = string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Ім'я одержувача не може бути порожнім.")
            : value.Trim();
    }

    public decimal WeightKg
    {
        get => _weightKg;
        private set => _weightKg = value > 0
            ? value
            : throw new ArgumentException("Вага посилки має бути більшою за 0 кг.");
    }

    public ShipmentStatus Status { get; set; } = ShipmentStatus.Created;

    public Parcel(string trackingNumber, string recipient, decimal weightKg)
    {
        TrackingNumber = trackingNumber;
        Recipient = recipient;
        WeightKg = weightKg;
    }
}
