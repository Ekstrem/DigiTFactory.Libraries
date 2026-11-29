// Обход S6: dotnet test в песочнице падает на testhost (Win32Exception 5).
// Запускает xunit.console.dll (пакет xunit.runner.console) напрямую, без VSTest.
// Для тестовых проектов на xUnit 2 (Microsoft.NET.Test.Sdk). Для новых проектов
// предпочитайте templates/test-runner-v3 — там self-hosted xUnit v3 без внешнего раннера.
//
//   dotnet run --project tools/TestRunner -- <tests.dll> [<tests.dll> ...] [--report <dir>]
//
// Путь к сборке: src/My.Tests/bin/Release/net8.0/My.Tests.dll

using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

if (args.Length == 0)
{
    Console.Error.WriteLine("Использование: TestRunner <test-assembly.dll> [...] [--report <dir>]");
    return 2;
}

var reportIndex = Array.IndexOf(args, "--report");
// Отделяем пути сборок от опций ЯВНО, индексом значения опции.
// Проверено на регрессию: фильтр вида «i != reportIndex + 1» при reportIndex = -1
// превращается в «i != 0» и молча выбрасывает первую сборку.
var optionValueIndexes = new HashSet<int>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--report" && i + 1 < args.Length) optionValueIndexes.Add(i + 1);
}
var assemblies0 = args
    .Select((a, i) => (a, i))
    .Where(x => x.a != "--report" && !optionValueIndexes.Contains(x.i))
    .Select(x => Path.GetFullPath(x.a))
    .ToArray();
if (assemblies0.Length == 0)
{
    Console.Error.WriteLine("Не заданы тестовые сборки.");
    return 2;
}

// Отчёт по умолчанию — рядом с ПЕРВОЙ тестовой сборкой, а не в текущем каталоге:
// при запуске из чужой папки TestResults не должен оказаться там.
var reportDirectory = reportIndex >= 0 && args.Length > reportIndex + 1
    ? Path.GetFullPath(args[reportIndex + 1])
    : Path.Combine(Path.GetDirectoryName(assemblies0[0])!, "TestResults");
Directory.CreateDirectory(reportDirectory);

var assemblies = assemblies0;
foreach (var assembly in assemblies)
{
    if (!File.Exists(assembly))
    {
        Console.Error.WriteLine($"Сборка не найдена: {assembly}");
        return 2;
    }
}

// 1. Папка пакетов NuGet: env NUGET_PACKAGES || стандартная.
var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

// 2. Версия xunit.runner.console — из deps.json тестовой сборки, а не из props-файла.
//    Это работает и с центральным управлением пакетами, и без него.
var depsPath = Path.ChangeExtension(assemblies[0], ".deps.json");

// Фолбэк: если раннер не упомянут в deps.json тестовой сборки — берём любую версию из кэша NuGet.
var consoleVersion = FindConsoleRunnerVersion(depsPath)
    ?? Directory.GetDirectories(Path.Combine(packages, "xunit.runner.console"))
        .Select(d => Path.GetFileName(d))
        .OrderBy(v => Version.TryParse(v, out var x) ? x : new Version(0, 0))
        .LastOrDefault();

if (consoleVersion is null)
{
    Console.Error.WriteLine(
        "xunit.runner.console не найден. Добавьте в тестовый проект:" + Environment.NewLine +
        "  <PackageVersion Include=\"xunit.runner.console\" Version=\"2.9.2\" />" + Environment.NewLine +
        "и повторите dotnet restore.");
    return 2;
}

var tfm = ReadTargetFramework(depsPath) ?? "net8.0";

// 3. Папка раннера в пакете. Для net8.0-сборок подходит net6.0-раннер (поднимается runtimeconfig ниже).
//      Перебирать все папки нельзя: рядом лежат net452, net471 и т.п. без xunit.console.dll.
var toolsRoot = Path.Combine(packages, "xunit.runner.console", consoleVersion, "tools");
if (!Directory.Exists(toolsRoot))
{
    Console.Error.WriteLine($"Пакет xunit.runner.console {consoleVersion} не восстановлен: нет {toolsRoot}." + Environment.NewLine +
        "Выполните dotnet restore тестового проекта.");
    return 2;
}
var runnerDir = new[] { "net6.0", "netcoreapp2.0", "netcoreapp1.0" }
    .Select(name => Path.Combine(toolsRoot, name))
    .FirstOrDefault(Directory.Exists)
    ?? throw new InvalidOperationException($"В {toolsRoot} нет папки net6.0 / netcoreapp2.0 / netcoreapp1.0.");
var runner = Path.Combine(runnerDir, "xunit.console.dll");

Console.WriteLine($"xunit.runner.console {consoleVersion} ({Path.GetFileName(runnerDir)}) → {tfm}");

// 4. runtimeconfig: поднимаем net6.0-раннер до TFM тестовой сборки.
var runtimeConfig = Path.Combine(reportDirectory, "xunit.console.runtimeconfig.json");
File.WriteAllText(runtimeConfig, JsonSerializer.Serialize(new
{
    runtimeOptions = new
    {
        tfm,
        frameworks = new object[]
        {
            new { name = "Microsoft.NETCore.App", version = FrameworkVersion(tfm) },
            new { name = "Microsoft.AspNetCore.App", version = FrameworkVersion(tfm) },
        },
        rollForward = "LatestMajor",
    },
}));

var failed = false;
foreach (var assembly in assemblies)
{
    // WebApplicationFactory ищет {App}.deps.json в AppContext.BaseDirectory — кладём раннер рядом с тестами.
    var testDirectory = Path.GetDirectoryName(assembly)!;
    foreach (var file in Directory.GetFiles(runnerDir).Where(f => f.EndsWith(".dll") || f.EndsWith(".json")))
    {
        if (Path.GetFileName(file) == "xunit.console.deps.json") continue;
        File.Copy(file, Path.Combine(testDirectory, Path.GetFileName(file)), overwrite: true);
    }

    var logPath = Path.Combine(reportDirectory, Path.GetFileNameWithoutExtension(assembly) + ".log");
    Console.WriteLine($"\n=== {Path.GetFileName(assembly)}");

    // Аргументы задаются ДО Process.Start: после запуска ArgumentList уже не действует.
    var startInfo = new ProcessStartInfo("dotnet")
    {
        UseShellExecute = false,
        WorkingDirectory = reportDirectory,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    startInfo.ArgumentList.Add("exec");
    startInfo.ArgumentList.Add("--runtimeconfig");
    startInfo.ArgumentList.Add(runtimeConfig);
    startInfo.ArgumentList.Add(Path.Combine(testDirectory, Path.GetFileName(runner)));
    startInfo.ArgumentList.Add(assembly);
    startInfo.ArgumentList.Add("-noshadow");
    startInfo.ArgumentList.Add("-parallel");
    startInfo.ArgumentList.Add("none");

    using var process = Process.Start(startInfo)
        ?? throw new InvalidOperationException("Не удалось запустить dotnet.");

    var outputTask = process.StandardOutput.ReadToEndAsync();
    var errorTask = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();

    // Оба потока читаем параллельно: иначе большой вывод может заблокировать дочерний процесс.
    var output = await outputTask + await errorTask;
    await File.WriteAllTextAsync(logPath, output);
    await Console.Out.WriteAsync(output);

    // Итоговую строку — в конец, чтобы она не потерялась в логе.
    var summary = Regex.Match(output, @"Total:\s*\d+,\s*Errors:\s*\d+,\s*Failed:\s*\d+,\s*Skipped:\s*\d+").Value;
    Console.WriteLine(summary.Length > 0 ? $"  {summary}  (лог: {logPath})" : $"  итог не распознан, см. {logPath}");

    if (process.ExitCode != 0) failed = true;
}

return failed ? 1 : 0;

static string? FindConsoleRunnerVersion(string depsPath)
{
    if (!File.Exists(depsPath)) return null;
    using var doc = JsonDocument.Parse(File.ReadAllText(depsPath));
    if (!doc.RootElement.TryGetProperty("libraries", out var libs)) return null;
    foreach (var lib in libs.EnumerateObject())
    {
        var name = lib.Name.Split('/')[0];
        if (name.Equals("xunit.runner.console", StringComparison.OrdinalIgnoreCase))
            return lib.Name.Split('/').ElementAtOrDefault(1);
    }
    return null;
}

// TFM тестовой сборки. В deps.json цель записана как ".NETCoreApp,Version=v8.0" или "net8.0".
static string? ReadTargetFramework(string depsPath)
{
    if (!File.Exists(depsPath)) return null;
    using var doc = JsonDocument.Parse(File.ReadAllText(depsPath));
    if (!doc.RootElement.TryGetProperty("targets", out var targets)) return null;
    foreach (var t in targets.EnumerateObject())
    {
        var m = Regex.Match(t.Name, @"(?:v|net)(\d+\.\d+)");
        if (m.Success) return "net" + m.Groups[1].Value;
    }
    return null;
}

static string FrameworkVersion(string tfm) => Regex.Match(tfm, @"\d+\.\d+").Value + ".0";
