namespace ParcelTracker;

// Статуси посилки в порядку проходження: наступний = поточний + 1
public enum ShipmentStatus
{
    Created,
    InTransit,
    Arrived,
    Received
}
