using System.Globalization;
using System.Text;

namespace ParcelTracker;

class Program
{
    // Іменовані тарифи: лямбди, що передаються в SetTariff без зміни коду Tracker<T>
    static readonly (string Name, Func<Parcel, decimal>? Rule)[] Tariffs =
    {
        ("Стандартний (вага × 40 грн)", null),
        ("Фіксований (70 грн)", p => 70m),
        ("Експрес (100 грн + вага × 60 грн)", p => 100 + p.WeightKg * 60),
        ("Акційний (стандартний − 20 %)", p => p.WeightKg * 40 * 0.8m)
    };

    static string _currentTariff = Tariffs[0].Name;

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        Tracker<Parcel> tracker = new();
        List<string> history = new();

        // Підписник 1 — іменований метод: SMS одержувачу
        tracker.StatusChanged += SendSms;
        // Підписник 2 — лямбда: запис зміни в історію статусів
        tracker.StatusChanged += (sender, e) =>
            history.Add($"{e.ChangedAt:dd.MM.yyyy HH:mm:ss}  {e.Shipment.TrackingNumber,-8} "
                        + $"{e.OldStatus} -> {e.NewStatus}");

        // Початкові дані
        tracker.Add(new Parcel("UA-1001", "Олена Коваль", 2m));
        tracker.Add(new Parcel("UA-1002", "Андрій Мельник", 5.5m));
        tracker.Add(new Parcel("UA-1003", "Ірина Бойко", 0.8m));
        tracker.Add(new Parcel("UA-1004", "Тарас Ткаченко", 12m));

        bool isRunning = true;

        while (isRunning)
        {
            PrintMenu();
            int choice = ReadInt("Ваш вибір: ", 0, 5);

            isRunning = choice switch
            {
                1 => HandleAddParcel(tracker),
                2 => HandleShowParcels(tracker),
                3 => HandleAdvanceStatus(tracker),
                4 => HandleChooseTariff(tracker),
                5 => HandleShowHistory(history),
                0 => false,
                _ => true // недосяжно: ReadInt обмежує ввід діапазоном 0-5
            };
        }

        Console.WriteLine("Роботу завершено.");
    }

    static void PrintMenu()
    {
        Console.WriteLine("\n=== Відстеження посилок ===");
        Console.WriteLine("0. Вихід");
        Console.WriteLine("1. Додати посилку");
        Console.WriteLine("2. Показати посилки");
        Console.WriteLine("3. Оновити статус посилки");
        Console.WriteLine("4. Обрати тариф");
        Console.WriteLine("5. Показати історію статусів");
    }

    // === Обробник події (іменований метод) ===

    // Сигнатура за шаблоном .NET: sender — трекер, що спричинив подію, e — дані зміни
    static void SendSms(object? sender, StatusChangedEventArgs<Parcel> e)
    {
        Parcel parcel = e.Shipment;
        string text = e.NewStatus switch
        {
            ShipmentStatus.InTransit => $"посилка {parcel.TrackingNumber} у дорозі",
            ShipmentStatus.Arrived => $"посилка {parcel.TrackingNumber} прибула у відділення. "
                                      + $"До сплати {CostOf(sender, parcel)}, "
                                      + $"код отримання {Random.Shared.Next(1000, 10000)}",
            ShipmentStatus.Received => $"посилку {parcel.TrackingNumber} отримано. Дякуємо!",
            _ => $"посилка {parcel.TrackingNumber}: статус {e.NewStatus}"
        };
        Console.WriteLine($"  [SMS → {parcel.Recipient}] {text}");
    }

    static string CostOf(object? sender, Parcel parcel) =>
        sender is Tracker<Parcel> tracker ? $"{tracker.GetCost(parcel):F2} грн" : "-";

    // === Методи для пунктів меню ===

    static bool HandleAddParcel(Tracker<Parcel> tracker)
    {
        string number = ReadText("Номер посилки (напр. UA-1005): ");
        string recipient = ReadText("Одержувач: ");
        decimal weight = ReadDecimal("Вага, кг: ");

        try
        {
            Parcel parcel = new(number, recipient, weight);
            tracker.Add(parcel);
            Console.WriteLine($"Додано: {parcel.TrackingNumber}, {parcel.Recipient}, "
                              + $"{parcel.WeightKg} кг, "
                              + $"вартість {tracker.GetCost(parcel):F2} грн.");
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine($"Помилка: {ex.Message} Посилку не додано.");
        }

        return true;
    }

    static bool HandleShowParcels(Tracker<Parcel> tracker)
    {
        if (tracker.Count == 0)
        {
            Console.WriteLine("Посилок немає.");
            return true;
        }

        Console.WriteLine($"Тариф: {_currentTariff}");
        Console.WriteLine($"{"Номер",-9} {"Одержувач",-16} {"Вага, кг",8} "
                          + $"{"Статус",-10} {"Вартість, грн",13}");
        // Дія для кожної посилки передається лямбдою
        tracker.ForEach(p => Console.WriteLine(
            $"{p.TrackingNumber,-9} {p.Recipient,-16} {p.WeightKg,8:0.##} "
            + $"{p.Status,-10} {tracker.GetCost(p),13:F2}"));
        return true;
    }

    static bool HandleAdvanceStatus(Tracker<Parcel> tracker)
    {
        string number = ReadText("Номер посилки: ");
        Parcel? parcel = tracker.Find(number);

        if (parcel is null)
        {
            Console.WriteLine($"Посилку {number.ToUpperInvariant()} не знайдено.");
        }
        else if (!tracker.AdvanceStatus(number))
        {
            // Граничний випадок: посилка вже отримана, статус не змінюється
            Console.WriteLine($"Посилку {parcel.TrackingNumber} вже отримано (Received), "
                              + "статус не змінено.");
        }
        else
        {
            Console.WriteLine($"Новий статус {parcel.TrackingNumber}: {parcel.Status}.");
        }

        return true;
    }

    static bool HandleChooseTariff(Tracker<Parcel> tracker)
    {
        for (int i = 0; i < Tariffs.Length; i++)
        {
            Console.WriteLine($"{i}. {Tariffs[i].Name}");
        }

        int index = ReadInt("Оберіть тариф: ", 0, Tariffs.Length - 1);
        tracker.SetTariff(Tariffs[index].Rule);   // null для стандартного тарифу
        _currentTariff = Tariffs[index].Name;
        Console.WriteLine($"Тариф змінено: {_currentTariff}.");
        return true;
    }

    static bool HandleShowHistory(List<string> history)
    {
        if (history.Count == 0)
        {
            Console.WriteLine("Історія порожня: статуси ще не змінювалися.");
            return true;
        }

        history.ForEach(record => Console.WriteLine(record));
        return true;
    }

    // === Введення з валідацією ===

    static string ReadText(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(input))
            {
                return input.Trim();
            }

            Console.WriteLine("Значення не може бути порожнім.");
        }
    }

    static decimal ReadDecimal(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string input = (Console.ReadLine() ?? "").Trim().Replace(',', '.');

            if (decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture,
                                 out decimal value))
            {
                return value;
            }

            Console.WriteLine("Помилка: введіть число, наприклад 2.5.");
        }
    }

    static int ReadInt(string prompt, int min = int.MinValue, int max = int.MaxValue)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (int.TryParse(input, out int value) && value >= min && value <= max)
            {
                return value;
            }

            Console.WriteLine($"Помилка: введіть ціле число від {min} до {max}.");
        }
    }
}
