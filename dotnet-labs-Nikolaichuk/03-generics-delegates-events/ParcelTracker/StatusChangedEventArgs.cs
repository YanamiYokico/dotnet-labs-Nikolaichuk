namespace ParcelTracker;

// Дані події StatusChanged: яка посилка, з якого статусу і в який перейшла
public class StatusChangedEventArgs<T> : EventArgs where T : IShipment
{
    public T Shipment { get; }
    public ShipmentStatus OldStatus { get; }
    public ShipmentStatus NewStatus { get; }
    public DateTime ChangedAt { get; }

    public StatusChangedEventArgs(T shipment, ShipmentStatus oldStatus, ShipmentStatus newStatus)
    {
        Shipment = shipment;
        OldStatus = oldStatus;
        NewStatus = newStatus;
        ChangedAt = DateTime.Now;
    }
}
