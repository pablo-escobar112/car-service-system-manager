using CarService.Contracts;
using CarService.Data.Entities;

namespace CarService.Data;

public static class DemoDataSeeder
{
    private static readonly (string Name, string Phone, string? Email)[] CustomerSeeds =
    [
        ("Кузнецов Андрей Петрович", "+7 905 114-22-81", "kuznetsov.ap@mail.ru"),
        ("Смирнова Ольга Викторовна", "+7 917 330-05-14", "o.smirnova@yandex.ru"),
        ("Фёдоров Игорь Сергеевич", "+7 961 872-40-09", null),
        ("Лебедева Марина Алексеевна", "+7 927 555-18-36", "lebedeva.m@gmail.com"),
        ("Воробьёв Денис Николаевич", "+7 903 209-77-52", null),
        ("Никитин Павел Романович", "+7 988 401-63-20", "nikitin.pr@mail.ru"),
        ("Гусева Татьяна Ильинична", "+7 937 618-29-47", null),
        ("Орлов Сергей Анатольевич", "+7 902 744-31-65", "orlov.sa@yandex.ru")
    ];

    private static readonly (string Make, string Model, string Plate, int Year)[] VehicleSeeds =
    [
        ("Volkswagen", "Polo", "А214ВС 134", 2018),
        ("Kia", "Rio", "Е507КН 134", 2020),
        ("Toyota", "Camry", "М882ТР 134", 2016),
        ("Hyundai", "Solaris", "О119АХ 34", 2019),
        ("Skoda", "Octavia", "Т640УК 134", 2017),
        ("Renault", "Duster", "В305НО 34", 2021),
        ("Lada", "Vesta", "Х771СЕ 134", 2022),
        ("Ford", "Focus", "К256МА 134", 2014),
        ("Nissan", "Qashqai", "С438РО 34", 2018)
    ];

    private static readonly (string Article, string Name, decimal Price, int Stock, int MinStock)[] PartSeeds =
    [
        ("OIL-5W30-4", "Масло моторное 5W-30, 4 л", 3450m, 18, 6),
        ("FLT-OIL-01", "Фильтр масляный", 620m, 24, 8),
        ("FLT-AIR-02", "Фильтр воздушный", 780m, 15, 6),
        ("FLT-CAB-03", "Фильтр салонный", 540m, 20, 6),
        ("PAD-FR-11", "Колодки тормозные передние", 3280m, 9, 4),
        ("PAD-RR-12", "Колодки тормозные задние", 2740m, 7, 4),
        ("DSC-FR-21", "Диск тормозной передний", 4150m, 6, 4),
        ("SPK-IR-31", "Свеча зажигания иридиевая", 890m, 32, 12),
        ("BLT-TM-41", "Ремень ГРМ в комплекте с роликами", 7900m, 4, 3),
        ("BAT-60-51", "Аккумулятор 60 А·ч", 8600m, 3, 3),
        ("SHK-FR-61", "Амортизатор передний", 5200m, 5, 4),
        ("BRK-FL-71", "Тормозная жидкость DOT 4, 1 л", 410m, 14, 6),
        ("CLN-AC-81", "Антифриз G12, 5 л", 1250m, 11, 5),
        ("WPR-BL-91", "Щётки стеклоочистителя, комплект", 1180m, 2, 4)
    ];

    private static readonly (string Name, decimal Price)[] WorkSeeds =
    [
        ("Замена масла и масляного фильтра", 1500m),
        ("Замена тормозных колодок", 2200m),
        ("Диагностика ходовой части", 1800m),
        ("Замена ремня ГРМ", 6500m),
        ("Компьютерная диагностика", 1400m),
        ("Замена свечей зажигания", 1300m),
        ("Замена амортизаторов", 3600m),
        ("Замена аккумулятора", 600m),
        ("Развал-схождение", 2800m)
    ];

    private static readonly string[] ProblemSeeds =
    [
        "Плановое техническое обслуживание",
        "Скрип при торможении",
        "Стук в передней подвеске",
        "Горит индикатор Check Engine",
        "Двигатель плохо запускается на холодную",
        "Вибрация руля на скорости",
        "Не держит заряд аккумулятор",
        "Течь масла под двигателем"
    ];

    public static async Task SeedAsync(CarServiceDbContext db, CancellationToken cancellationToken)
    {
        var random = new Random(2026);
        var customers = CustomerSeeds
            .Select(c => new Customer { Id = Guid.NewGuid(), FullName = c.Name, Phone = c.Phone, Email = c.Email })
            .ToList();

        var vehicles = new List<Vehicle>();
        for (var i = 0; i < VehicleSeeds.Length; i++)
        {
            var seed = VehicleSeeds[i];
            vehicles.Add(new Vehicle
            {
                Id = Guid.NewGuid(),
                CustomerId = customers[i % customers.Count].Id,
                Make = seed.Make,
                Model = seed.Model,
                RegistrationNumber = seed.Plate,
                Year = seed.Year
            });
        }

        var parts = PartSeeds
            .Select(p => new Part { Id = Guid.NewGuid(), Article = p.Article, Name = p.Name, Price = p.Price, Stock = p.Stock, MinStock = p.MinStock })
            .ToList();

        db.Customers.AddRange(customers);
        db.Vehicles.AddRange(vehicles);
        db.Parts.AddRange(parts);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        var orders = new List<ServiceOrder>();

        for (var monthsBack = 5; monthsBack >= 0; monthsBack--)
        {
            var monthStart = firstOfMonth.AddMonths(-monthsBack);
            var daysInMonth = monthsBack == 0 ? Math.Max(today.Day, 1) : DateTime.DaysInMonth(monthStart.Year, monthStart.Month);
            var count = monthsBack == 0 ? 9 : 5 + random.Next(0, 5);

            for (var n = 0; n < count; n++)
            {
                var vehicle = vehicles[random.Next(vehicles.Count)];
                var created = monthStart.AddDays(random.Next(0, daysInMonth));
                var status = monthsBack > 0 ? OrderStatus.Issued : CurrentMonthStatus(n);
                var order = new ServiceOrder
                {
                    Id = Guid.NewGuid(),
                    CustomerId = vehicle.CustomerId,
                    VehicleId = vehicle.Id,
                    ProblemDescription = ProblemSeeds[random.Next(ProblemSeeds.Length)],
                    Status = status,
                    CreatedAt = created
                };

                if (status is OrderStatus.Issued or OrderStatus.Completed or OrderStatus.Cancelled)
                {
                    var closed = created.AddDays(random.Next(1, 4));
                    order.ClosedAt = closed > today ? today : closed;
                }

                var workCount = random.Next(1, 3);
                for (var w = 0; w < workCount; w++)
                {
                    var work = WorkSeeds[random.Next(WorkSeeds.Length)];
                    order.Works.Add(new WorkItem { Id = Guid.NewGuid(), Name = work.Name, Price = work.Price });
                }

                if (status != OrderStatus.Cancelled)
                {
                    var partCount = random.Next(0, 3);
                    for (var p = 0; p < partCount; p++)
                    {
                        var part = parts[random.Next(parts.Count)];
                        order.Parts.Add(new OrderPart { Id = Guid.NewGuid(), PartId = part.Id, Quantity = random.Next(1, 3), UnitPrice = part.Price });
                    }
                }

                orders.Add(order);
            }
        }

        db.Orders.AddRange(orders.OrderBy(o => o.CreatedAt));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static OrderStatus CurrentMonthStatus(int index) => index switch
    {
        0 or 1 or 2 => OrderStatus.Issued,
        3 => OrderStatus.Completed,
        4 or 5 or 6 => OrderStatus.InProgress,
        7 => OrderStatus.Created,
        _ => OrderStatus.Cancelled
    };
}
