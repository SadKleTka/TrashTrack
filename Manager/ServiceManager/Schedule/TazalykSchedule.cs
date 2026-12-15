using System.Globalization;
using System.Text.Json;
using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Schedule;

namespace Manager.ServiceManager.Schedule;

/// <summary>
/// График подворового вывоза Тазалыка. Место ищется так:
/// район по 2ГИС → в его графике жилмассив с тем же названием (или улица с той же фамилией) → дни вывоза.
/// </summary>
public class TazalykSchedule : ITazalykSchedule
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    private static readonly Dictionary<DayOfWeek, string> OnDays = new()
    {
        [DayOfWeek.Monday] = "понедельникам", [DayOfWeek.Tuesday] = "вторникам", [DayOfWeek.Wednesday] = "средам",
        [DayOfWeek.Thursday] = "четвергам", [DayOfWeek.Friday] = "пятницам", [DayOfWeek.Saturday] = "субботам",
        [DayOfWeek.Sunday] = "воскресеньям"
    };

    // Слова, которые пишут по-разному или не пишут вовсе: «ж/м Көк-Жар» и «Кок-Жар» — одно место
    private static readonly string[] Noise = ["жилой массив", "жилмассив", "ж/м", "ж.м", "улица", "проспект", "переулок", "бульвар", "ул.", "пр."];

    private readonly ScheduleFile _file;

    public TazalykSchedule()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Schedule", "tazalyk-schedule.json");
        _file = File.Exists(path)
            ? JsonSerializer.Deserialize<ScheduleFile>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new()
            : new();
    }

    public DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(_file.UtcOffsetHours));

    /// <summary>
    /// Найти дни вывоза для места и составить текст для жителя и водителя
    /// </summary>
    public CollectionSchedule Find(PlaceArea place)
    {
        var result = new CollectionSchedule
        {
            District = place.District,
            LivingArea = place.LivingArea,
            Hours = _file.Hours,
            Source = _file.Source
        };

        var district = place.District == null
            ? null
            : _file.Districts.FirstOrDefault(d => Normalize(place.District).Contains(Normalize(d.Name)));
        if (district == null)
        {
            result.Text = "Район не определён — график Тазалыка для этого места не найден";
            return result;
        }

        var matches = MatchAreas(district, place);
        result.Areas = matches.Select(m => WithoutBrackets(m.Area)).Distinct().ToList();
        result.Days = matches.Select(m => m.Day).Distinct().OrderBy(d => ((int)d + 6) % 7).ToList();

        if (result.Days.Count == 0)
        {
            result.Text = $"{district.Name} район: места нет в графике подворового вывоза мэрии (он для частного сектора и жилмассивов) — " +
                          "площадку вывозят по заявкам, то есть по таким фото";
            return result;
        }

        var today = Today;
        result.Today = result.Days.Contains(today.DayOfWeek);
        result.Next = Enumerable.Range(result.Today == true ? 0 : 1, 7)
            .Select(today.AddDays)
            .First(d => result.Days.Contains(d.DayOfWeek));

        var when = "по " + string.Join(" и ", result.Days.Select(d => OnDays[d]));
        result.Text = $"{string.Join(", ", result.Areas)} ({district.Name} район): машина Тазалыка приезжает {when}, {_file.Hours}. " +
                      (result.Today == true
                          ? "Сегодня день вывоза по графику"
                          : $"Сегодня не по графику, следующий вывоз — {result.Next.Value.ToString("dddd, d MMMM", Ru)}");
        return result;
    }

    /// <summary>
    /// Записи графика района для места: точное совпадение жилмассива, иначе частичное, иначе улица по фамилии
    /// </summary>
    private static List<(DayOfWeek Day, string Area)> MatchAreas(ScheduleDistrict district, PlaceArea place)
    {
        var entries = district.Days
            .SelectMany(d => d.Value.Select(area => (Day: d.Key, Area: area)))
            .ToList();

        if (!string.IsNullOrWhiteSpace(place.LivingArea))
        {
            var living = Normalize(place.LivingArea);
            var areas = entries.Where(e => !IsStreet(e.Area) && !e.Area.StartsWith("квадрат")).ToList();

            var exact = areas.Where(e => AreaName(e.Area) == living).ToList();
            if (exact.Count > 0)
                return exact;

            var partial = areas.Where(e => AreaName(e.Area).Length >= 4 && living.Length >= 4 &&
                                           (living.Contains(AreaName(e.Area)) || AreaName(e.Area).Contains(living))).ToList();
            if (partial.Count > 0)
                return partial;
        }

        if (!string.IsNullOrWhiteSpace(place.Street))
        {
            var surname = LastWord(place.Street);
            return entries.Where(e => IsStreet(e.Area) && LastWord(e.Area) == surname).ToList();
        }

        return [];
    }

    /// <summary>
    /// Запись графика — улица или проспект, а не жилмассив
    /// </summary>
    private static bool IsStreet(string area) => area.StartsWith("ул.") || area.StartsWith("пр.");

    /// <summary>
    /// Название зоны для сравнения: «ж/м Арча-Бешик (Семетей — Садырбаева)» → «арчабешик»
    /// </summary>
    private static string AreaName(string area) => Normalize(WithoutBrackets(area));

    /// <summary>
    /// Название без уточнения в скобках
    /// </summary>
    private static string WithoutBrackets(string area)
    {
        var bracket = area.IndexOf('(');
        return (bracket > 0 ? area[..bracket] : area).Trim();
    }

    /// <summary>
    /// Фамилия из названия улицы: «ул. Ю. Абдрахманова» и «улица Юсупа Абдрахманова» → «абдрахманова»
    /// </summary>
    private static string LastWord(string street)
    {
        var words = Clean(street).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 ? string.Empty : new string(words[^1].Where(char.IsLetterOrDigit).ToArray());
    }

    /// <summary>
    /// Только буквы и цифры в нижнем регистре, без «ж/м», «улица» и кыргызских букв
    /// </summary>
    private static string Normalize(string text) => new(Clean(text).Where(char.IsLetterOrDigit).ToArray());

    /// <summary>
    /// Нижний регистр, кыргызские буквы → русские, служебные слова → пробелы
    /// </summary>
    private static string Clean(string text)
    {
        var s = text.ToLowerInvariant().Replace('ё', 'е').Replace('ө', 'о').Replace('ү', 'у').Replace('ң', 'н');
        foreach (var word in Noise)
            s = s.Replace(word, " ");
        return s;
    }

    private sealed class ScheduleFile
    {
        public string Source { get; set; } = string.Empty;
        public string Hours { get; set; } = string.Empty;
        public int UtcOffsetHours { get; set; } = 6;
        public List<ScheduleDistrict> Districts { get; set; } = [];
    }

    private sealed class ScheduleDistrict
    {
        public string Name { get; set; } = string.Empty;
        public Dictionary<DayOfWeek, List<string>> Days { get; set; } = [];
    }
}
