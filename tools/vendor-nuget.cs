// Кладёт NuGet-пакеты ИИ (OnnxRuntime, ImageSharp и все их зависимости) в папку nuget-local/
// и пишет nuget.config, чтобы на компьютере без доступа к nuget.org они брались из репозитория.
//
// Запускать на машине, где Restore прошёл успешно (macOS, Windows, Linux), из корня репозитория:
//   dotnet run tools/vendor-nuget.cs
// Потом: git add -A && git commit -m "Локальные NuGet-пакеты для ИИ" && git push
//
// Необязательные параметры: --roots Id1,Id2   --assets путь/к/project.assets.json   --trim-over 95
//
// Пакеты больше --trim-over МБ (OnnxRuntime) обрезаются: из runtimes/ остаются только Windows, macOS и Linux
// (без iOS, Android и т.п.), подпись .signature.p7s удаляется — после обрезки она всё равно не сойдётся,
// а неподписанные пакеты из локальной папки NuGet принимает. Так пакет влезает в GitHub без Git LFS.

// Без AOT: иначе dotnet run тянет с nuget.org пакет компилятора, а скрипту он не нужен
#:property PublishAot=false

using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

var roots = new List<string> { "Microsoft.ML.OnnxRuntime", "SixLabors.ImageSharp" };
var assetsRelative = Path.Combine("Manager", "ServiceManager", "obj", "project.assets.json");
var trimOverMb = 95.0;
var keepRuntimes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "win-x64", "win-arm64", "osx-x64", "osx-arm64", "linux-x64", "linux-arm64"
};

for (var i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--roots") roots = args[i + 1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    if (args[i] == "--assets") assetsRelative = args[i + 1];
    if (args[i] == "--trim-over") trimOverMb = double.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
}

var repo = FindRepoRoot(Directory.GetCurrentDirectory())
    ?? Fail("Запустите из папки репозитория (рядом с TrashTrack.sln).");

var assetsPath = Path.Combine(repo, assetsRelative);
if (!File.Exists(assetsPath))
    Fail($"Нет {assetsRelative}. Сначала сделайте Restore решения.");

var globalPackages = GetGlobalPackagesFolder();
if (!Directory.Exists(globalPackages))
    Fail($"Не найдена папка пакетов: {globalPackages}");

// Граф зависимостей из project.assets.json: id -> (Id, Version, зависимости)
using var assets = JsonDocument.Parse(File.ReadAllText(assetsPath));
var target = assets.RootElement.GetProperty("targets").EnumerateObject()
    .First(t => !t.Name.Contains('/')).Value;

var packages = new Dictionary<string, (string Id, string Version, List<string> Deps)>(StringComparer.OrdinalIgnoreCase);
foreach (var entry in target.EnumerateObject())
{
    if (!entry.Value.TryGetProperty("type", out var type) || type.GetString() != "package")
        continue;

    var parts = entry.Name.Split('/', 2);
    var deps = entry.Value.TryGetProperty("dependencies", out var d)
        ? d.EnumerateObject().Select(p => p.Name).ToList()
        : new List<string>();
    packages[parts[0]] = (parts[0], parts[1], deps);
}

// Все пакеты, до которых можно дойти от корневых
var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
var queue = new Queue<string>();
foreach (var root in roots)
{
    if (!packages.ContainsKey(root))
        Fail($"Пакет {root} не найден в {assetsRelative}. Restore прошёл без ошибок?");
    queue.Enqueue(root);
}
while (queue.Count > 0)
{
    var id = queue.Dequeue();
    if (!needed.Add(id)) continue;
    foreach (var dep in packages[id].Deps)
        if (packages.ContainsKey(dep)) queue.Enqueue(dep);
}

var feed = Path.Combine(repo, "nuget-local");
Directory.CreateDirectory(feed);

var copied = new List<string>();
var hasLarge = false;
foreach (var id in needed.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
{
    var (realId, version, _) = packages[id];
    var lowerId = realId.ToLowerInvariant();
    var lowerVersion = version.ToLowerInvariant();
    var source = Path.Combine(globalPackages, lowerId, lowerVersion, $"{lowerId}.{lowerVersion}.nupkg");
    if (!File.Exists(source))
        Fail($"Нет файла {source}");

    var destination = Path.Combine(feed, Path.GetFileName(source));
    File.Copy(source, destination, overwrite: true);
    var sizeMb = ToMb(new FileInfo(source).Length);
    var note = "";
    if (sizeMb > trimOverMb)
    {
        var trimmedMb = ToMb(TrimPackage(destination, keepRuntimes));
        note = $"  обрезан с {sizeMb:F1} МБ (оставлены {string.Join(", ", keepRuntimes)})";
        sizeMb = trimmedMb;
    }

    hasLarge |= sizeMb > 95;
    copied.Add(realId);
    Console.WriteLine($"{realId,-50} {version,-10} {sizeMb,8:F1} MB{note}");
}

// nuget.config: эти пакеты берутся только из nuget-local, остальное — с nuget.org
var config = new StringBuilder();
config.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
config.AppendLine("<!-- Сгенерировано tools/vendor-nuget.cs. Пакеты ИИ лежат в nuget-local/, потому что в рабочей сети nuget.org недоступен. -->");
config.AppendLine("<configuration>");
config.AppendLine("  <packageSources>");
config.AppendLine("    <add key=\"nuget.org\" value=\"https://api.nuget.org/v3/index.json\" protocolVersion=\"3\" />");
config.AppendLine("    <add key=\"local\" value=\"nuget-local\" />");
config.AppendLine("  </packageSources>");
config.AppendLine("  <packageSourceMapping>");
config.AppendLine("    <packageSource key=\"nuget.org\">");
config.AppendLine("      <package pattern=\"*\" />");
config.AppendLine("    </packageSource>");
config.AppendLine("    <packageSource key=\"local\">");
foreach (var id in copied.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
    config.AppendLine($"      <package pattern=\"{id}\" />");
config.AppendLine("    </packageSource>");
config.AppendLine("  </packageSourceMapping>");
config.AppendLine("</configuration>");
File.WriteAllText(Path.Combine(repo, "nuget.config"), config.ToString(), new UTF8Encoding(false));

Console.WriteLine();
Console.WriteLine($"Готово: {copied.Count} пакетов в nuget-local/, nuget.config обновлён.");

// GitHub не принимает файлы больше 100 МБ: такие пакеты храним через Git LFS
if (hasLarge)
{
    if (Run("git", "lfs install") != 0 || Run("git", "lfs track \"nuget-local/*.nupkg\"") != 0)
    {
        Console.WriteLine();
        Console.WriteLine("Есть пакеты больше 95 МБ, а Git LFS не установлен. НЕ коммитьте, пока не поставите его:");
        Console.WriteLine("  macOS: brew install git-lfs   (потом снова: dotnet run tools/vendor-nuget.cs)");
        return 1;
    }
    Console.WriteLine("Есть пакеты больше 95 МБ: nuget-local/*.nupkg переведены в Git LFS (.gitattributes).");
}

Console.WriteLine("Дальше: git add -A && git commit -m \"Локальные NuGet-пакеты для ИИ\" && git push");
return 0;

static double ToMb(long bytes) => bytes / 1024.0 / 1024.0;

// Пересобирает .nupkg без чужих платформ в runtimes/ и без подписи; возвращает новый размер
static long TrimPackage(string path, HashSet<string> keepRuntimes)
{
    var temp = path + ".tmp";
    using (var source = ZipFile.OpenRead(path))
    using (var target = ZipFile.Open(temp, ZipArchiveMode.Create))
    {
        foreach (var entry in source.Entries)
        {
            if (entry.FullName.Equals(".signature.p7s", StringComparison.OrdinalIgnoreCase))
                continue;

            var parts = entry.FullName.Split('/');
            if (parts.Length > 2 && parts[0].Equals("runtimes", StringComparison.OrdinalIgnoreCase) && !keepRuntimes.Contains(parts[1]))
                continue;

            var copy = target.CreateEntry(entry.FullName, CompressionLevel.Optimal);
            try { copy.LastWriteTime = entry.LastWriteTime; } catch (ArgumentOutOfRangeException) { }
            using var input = entry.Open();
            using var output = copy.Open();
            input.CopyTo(output);
        }
    }

    File.Move(temp, path, overwrite: true);
    return new FileInfo(path).Length;
}

static string? FindRepoRoot(string start)
{
    for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "TrashTrack.sln")))
            return dir.FullName;
    return null;
}

static string GetGlobalPackagesFolder()
{
    var fromEnv = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
    if (!string.IsNullOrWhiteSpace(fromEnv))
        return fromEnv;
    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
}

static int Run(string file, string arguments)
{
    try
    {
        using var process = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = false });
        process!.WaitForExit();
        return process.ExitCode;
    }
    catch
    {
        return -1;
    }
}

static string Fail(string message)
{
    Console.Error.WriteLine(message);
    Environment.Exit(1);
    return message;
}
