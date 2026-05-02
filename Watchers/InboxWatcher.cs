using System.Text.Json;
using System.Text.Encodings.Web;
using OrderFlow.Console.Models;
using OrderFlow.Console.Services;

namespace OrderFlow.Console.Watchers;

public class InboxWatcher : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly OrderPipeline _pipeline;
    private readonly string _inboxPath;
    private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(2);
    private readonly HashSet<string> _processing = new HashSet<string>();
    private readonly object _lock = new object();

    private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    public InboxWatcher(string inboxPath, OrderPipeline pipeline)
    {
        _inboxPath = inboxPath;
        _pipeline  = pipeline;

        Directory.CreateDirectory(inboxPath);
        Directory.CreateDirectory(Path.Combine(inboxPath, "processed"));
        Directory.CreateDirectory(Path.Combine(inboxPath, "failed"));

        _watcher = new FileSystemWatcher
        {
            Path                  = inboxPath,
            Filter                = "*.json",
            NotifyFilter          = NotifyFilters.FileName | NotifyFilters.LastWrite,
            IncludeSubdirectories = false,
            InternalBufferSize    = 64 * 1024
        };

        _watcher.Created += OnFileCreated;
        _watcher.Error   += OnWatcherError;
    }

    public void Start()
    {
        _watcher.EnableRaisingEvents = true;
        System.Console.WriteLine($"[Watcher] Obserwuje folder: {_inboxPath}");
    }

    public void Stop()
    {
        _watcher.EnableRaisingEvents = false;
        System.Console.WriteLine("[Watcher] Zatrzymany");
    }

    private void OnFileCreated(object sender, FileSystemEventArgs e)
    {
        lock (_lock)
        {
            if (_processing.Contains(e.FullPath))
                return;
            _processing.Add(e.FullPath);
        }

        _ = ProcessFileAsync(e.FullPath);
    }

    private async Task ProcessFileAsync(string filePath)
    {
        await _semaphore.WaitAsync();
        try
        {
            System.Console.WriteLine($"\n[Watcher] Wykryto plik: {Path.GetFileName(filePath)}");

            var content = await ReadWithRetryAsync(filePath);
            if (content == null)
            {
                await MoveToFailedAsync(filePath, "Nie udalo sie odczytac pliku po 5 probach");
                return;
            }

            List<Order>? importedOrders;
            try
            {
                importedOrders = JsonSerializer.Deserialize<List<Order>>(content, _jsonOptions);
            }
            catch (JsonException ex)
            {
                await MoveToFailedAsync(filePath, $"Blad deserializacji JSON: {ex.Message}");
                return;
            }

            if (importedOrders == null || importedOrders.Count == 0)
            {
                await MoveToFailedAsync(filePath, "Plik nie zawiera zadnych zamowien");
                return;
            }

            System.Console.WriteLine($"[Watcher] Importuje {importedOrders.Count} zamowien...");

            foreach (var order in importedOrders)
            {
                await _pipeline.ProcessOrderAsync(order);
            }

            await MoveToProcessedAsync(filePath);
        }
        catch (Exception ex)
        {
            System.Console.WriteLine($"[Watcher] Nieoczekiwany blad: {ex.Message}");
            try { await MoveToFailedAsync(filePath, ex.Message); } catch { /* ignoruj */ }
        }
        finally
        {
            _semaphore.Release();

            lock (_lock)
                _processing.Remove(filePath);
        }
    }

    private static async Task<string?> ReadWithRetryAsync(string path, int retries = 5)
    {
        for (int i = 0; i < retries; i++)
        {
            try
            {
                return await File.ReadAllTextAsync(path);
            }
            catch (IOException)
            {
                System.Console.WriteLine($"[Watcher] Plik zajety — proba {i + 1}/{retries}...");
                await Task.Delay(300);
            }
        }
        return null;
    }

    private async Task MoveToProcessedAsync(string filePath)
    {
        var dest = Path.Combine(_inboxPath, "processed", Path.GetFileName(filePath));

        if (File.Exists(dest))
            dest = Path.Combine(_inboxPath, "processed",
                $"{Path.GetFileNameWithoutExtension(filePath)}_{DateTime.Now:HHmmss}.json");

        await Task.Run(() => File.Move(filePath, dest));
        System.Console.WriteLine($"[Watcher] Przeniesiono do processed/: {Path.GetFileName(dest)}");
    }


    private async Task MoveToFailedAsync(string filePath, string reason)
    {
        var name = Path.GetFileName(filePath);
        var dest = Path.Combine(_inboxPath, "failed", name);

        if (File.Exists(dest))
            dest = Path.Combine(_inboxPath, "failed",
                $"{Path.GetFileNameWithoutExtension(filePath)}_{DateTime.Now:HHmmss}.json");

        await Task.Run(() => File.Move(filePath, dest));

        var errorFile = dest + ".error.txt";
        await File.WriteAllTextAsync(errorFile,
            $"[{DateTime.Now:s}] Blad przetwarzania pliku: {name}\nPowod: {reason}\n");

        System.Console.WriteLine($"[Watcher] Blad — przeniesiono do failed/: {name}");
        System.Console.WriteLine($"[Watcher] Opis bledu zapisano w: {Path.GetFileName(errorFile)}");
    }

    private static void OnWatcherError(object sender, ErrorEventArgs e)
    {
        System.Console.WriteLine($"[Watcher] Blad FileSystemWatcher: {e.GetException().Message}");
    }

    public void Dispose()
    {
        _watcher.EnableRaisingEvents = false;
        _watcher.Dispose();
        _semaphore.Dispose();
    }
}
