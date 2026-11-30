namespace ParcelTracker;

// Спільний контракт відправлень: його вимагає обмеження where T : IShipment у Tracker<T>
public interface IShipment
{
    string TrackingNumber { get; }
    decimal WeightKg { get; }
    ShipmentStatus Status { get; set; }
}
