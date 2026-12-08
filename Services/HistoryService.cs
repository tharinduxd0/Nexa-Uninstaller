using System.Text.Json;
using NexaUninstaller.Models;

namespace NexaUninstaller.Services;

public sealed class HistoryService
{
    private readonly string _historyPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NexaUninstaller",
        "uninstall-history.json");

    public IReadOnlyList<UninstallRecord> Load()
    {
        if (!File.Exists(_historyPath))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<UninstallRecord>>(File.ReadAllText(_historyPath)) ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The uninstall history file is invalid: {_historyPath}", exception);
        }
    }

    public void Add(UninstallRecord record)
    {
        var history = Load().Prepend(record).Take(100).ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(_historyPath)!);
        File.WriteAllText(_historyPath, JsonSerializer.Serialize(history, new JsonSerializerOptions { WriteIndented = true }));
    }
}
