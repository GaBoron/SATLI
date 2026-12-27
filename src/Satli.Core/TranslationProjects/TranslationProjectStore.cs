using System.Text;
using System.Text.Json;
using Satli.Core.FileSystem;
using Satli.Core.Formats;

namespace Satli.Core.TranslationProjects;

public sealed class TranslationProjectStore(string directory)
{
    private const int MaximumFileBytes = 128 * 1024 * 1024;

    // The editor and the project list open separate stores for the same directory.
    private static readonly SemaphoreSlim WriteGate = new(1, 1);

    private string ProjectPath(Guid id) => Path.Combine(directory, $"{id:N}.json");

    public async Task SaveAsync(TranslationProject project)
    {
        await WriteGate.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                Validate(project);
                var path = ProjectPath(project.Id);
                FileOperations.EnsureNoReparsePoints(path);
                if (project.StoredFingerprint is { } fingerprint)
                {
                    if (!File.Exists(path))
                        throw new InvalidDataException("草稿已移除或无法访问，不能覆盖保存。");
                    if (new FileInfo(path).Length > MaximumFileBytes || FileOperations.Sha256(path) != fingerprint)
                        throw new InvalidDataException("草稿已更改，请重新加载最新内容后再保存。");
                }
                else if (File.Exists(path))
                {
                    throw new InvalidDataException("草稿已存在，不能覆盖保存。");
                }
                var previousSavedAt = project.SavedAt;
                project.SavedAt = DateTimeOffset.UtcNow;
                try
                {
                    var bytes = JsonSerializer.SerializeToUtf8Bytes(project, new JsonSerializerOptions
                        { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                    FileOperations.WriteDurable(path, bytes);
                    project.StoredFingerprint = FileOperations.Sha256(bytes);
                }
                catch
                {
                    project.SavedAt = previousSavedAt;
                    throw;
                }
            });
        }
        finally { WriteGate.Release(); }
    }

    public async Task DeleteAsync(TranslationProject project, CancellationToken cancellationToken = default)
    {
        var fingerprint = project.StoredFingerprint;
        if (project.Id == Guid.Empty || fingerprint is null)
            throw new InvalidDataException("请选择已保存的草稿。");
        var path = ProjectPath(project.Id);
        await WriteGate.WaitAsync(cancellationToken);
        try
        {
            await Task.Run(() =>
            {
                FileOperations.EnsureNoReparsePoints(path);
                if (new FileInfo(path).Length > MaximumFileBytes || FileOperations.Sha256(path) != fingerprint)
                    throw new InvalidDataException("草稿已更改，请核对最新内容后再删除。");
                cancellationToken.ThrowIfCancellationRequested();
                RecycleBin.FileIfExists(path);
                if (File.Exists(path))
                    throw new IOException("无法将草稿移入回收站。");
            }, cancellationToken);
        }
        finally { WriteGate.Release(); }
    }

    public async Task<(IReadOnlyList<TranslationProject> Projects, int Failed)> LoadAllAsync()
    {
        if (!Directory.Exists(directory)) return ([], 0);
        var projects = new List<TranslationProject>();
        var failed = 0;
        foreach (var path in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            try
            {
                if (new FileInfo(path).Length > MaximumFileBytes) throw new InvalidDataException();
                var bytes = await File.ReadAllBytesAsync(path).ConfigureAwait(false);
                var project = Deserialize(bytes) ?? throw new InvalidDataException();
                Validate(project);
                if (Path.GetFileNameWithoutExtension(path) != project.Id.ToString("N")) throw new InvalidDataException();
                project.StoredFingerprint = FileOperations.Sha256(bytes);
                projects.Add(project);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException
                or JsonException or ArgumentException or SatliException or InvalidOperationException)
            { failed++; }
        }
        return (projects.OrderByDescending(project => project.SavedAt).ToArray(), failed);
    }

    private static TranslationProject? Deserialize(byte[] bytes)
    {
        // Our writer emits UTF-8 JSON without a BOM. Keep encoding detection for other files.
        if (bytes is [(byte)'{', ..])
            return JsonSerializer.Deserialize<TranslationProject>(bytes);
        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8);
        return JsonSerializer.Deserialize<TranslationProject>(reader.ReadToEnd());
    }

    private static void Validate(TranslationProject project)
    {
        if (project.Version != 1 || project.Id == Guid.Empty || project.Edits is null
            || project.Edits.Values.Any(value => value is null || value.Name is null || value.Description is null)
            || project.VariantId is null || project.TargetLanguage is null
            || !uint.TryParse(project.AppId, out var id) || id == 0
            || id.ToString() != project.AppId || !System.Text.RegularExpressions.Regex.IsMatch(project.VariantId, @"\A[a-z0-9][a-z0-9-]{0,63}\z")
            || !System.Text.RegularExpressions.Regex.IsMatch(project.TargetLanguage, @"\A[a-z][a-z0-9_]{1,31}\z"))
            throw new InvalidDataException("翻译工程标识无效。");
        if (project.Original is null) return;
        var bytes = TranslationJsonExport.Serialize(project.Original);
        TranslationJson.Parse(bytes, project.AppId, allowIncomplete: true);
        if (FileOperations.Sha256(bytes) != project.SourceFingerprint
            || project.Original["variant_id"]!.GetValue<string>() != project.VariantId
            || project.Edits.Keys.Any(key => !project.Original["achievements"]!.AsObject().ContainsKey(key)))
            throw new InvalidDataException("翻译工程来源或 API ID 不一致。");
        project.Build(forPublication: false);
    }
}
