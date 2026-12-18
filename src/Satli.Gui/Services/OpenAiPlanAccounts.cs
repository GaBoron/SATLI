using System.Text;
using System.Text.Json;
using Satli.Core;
using Satli.Core.FileSystem;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal sealed record PlanAccount(string Id, string Label, bool SignedIn);

/// <summary>Keep rotating tokens outside GUI settings so unrelated settings saves cannot roll them back.</summary>
internal sealed class OpenAiPlanAccounts(string path)
{
    private sealed record Vault(string Host, List<PlanRegistration> Accounts);
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SATLI.OpenAiPlan.v1");
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<PlanAccount[]> ListAsync(CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            var store = await LoadAsync(token);
            return store.Accounts.Select((account, i) => new PlanAccount(account.Id,
                $"{i + 1} · {account.Email}" + (account.Tokens is null ? UiText.Get("AiSignedOutSuffix") : ""),
                account.Tokens is not null)).ToArray();
        }
        finally { _gate.Release(); }
    }

    public async Task<(string Id, bool First)> SignInAsync(HttpClient http, string? id,
        Func<Uri, Task<bool>> launch, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            var store = await LoadAsync(token);
            if (!File.Exists(path)) await SaveAsync(store);
            var existing = id is null ? null : Find(store, id);
            var account = await new OpenAiPlanAuthorization(http).AuthorizeAsync(store.Host, existing, launch, token);
            token.ThrowIfCancellationRequested();
            var index = store.Accounts.FindIndex(a => a.Client == account.Client);
            if (index < 0) store.Accounts.Add(account);
            else
            {
                var previous = store.Accounts[index];
                if (account.Subject != previous.Subject) throw new IntegrityException("账户不匹配。");
                account = account with { Id = previous.Id };
                store.Accounts[index] = account;
            }
            await SaveAsync(store);
            return (account.Id, index < 0);
        }
        finally { _gate.Release(); }
    }

    public async Task<string> AccessAsync(HttpClient http, string id, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            var store = await LoadAsync(token);
            var account = Find(store, id);
            var tokens = account.Tokens ?? throw new UsageException(UiText.Get("AiSignInAgain"));
            if (tokens.Expires <= DateTimeOffset.UtcNow.AddMinutes(2))
            {
                tokens = await new OpenAiPlanAuthorization(http).RefreshAsync(account, token);
                store.Accounts[store.Accounts.IndexOf(account)] = account with { Tokens = tokens };
                // Once the provider rotates a refresh token, its replacement must be saved even on cancellation.
                await SaveAsync(store);
            }
            return tokens.Access;
        }
        finally { _gate.Release(); }
    }

    public async Task<bool> SignOutAsync(HttpClient? http, string id, CancellationToken token)
    {
        await _gate.WaitAsync(token);
        try
        {
            var store = await LoadAsync(token);
            var account = Find(store, id);
            var revoked = account.Tokens is null || http is not null
                && await new OpenAiPlanAuthorization(http).RevokeAsync(account, token);
            store.Accounts[store.Accounts.IndexOf(account)] = account with { Tokens = null };
            await SaveAsync(store);
            return revoked;
        }
        finally { _gate.Release(); }
    }

    private static PlanRegistration Find(Vault store, string id) => store.Accounts.SingleOrDefault(a => a.Id == id)
        ?? throw new UsageException(UiText.Get("AiSignInRequired"));

    private async Task<Vault> LoadAsync(CancellationToken token)
    {
        if (!File.Exists(path)) return new($"urn:uuid:{Guid.NewGuid():D}", []);
        var data = ProtectedDataMigration.Unprotect(await File.ReadAllTextAsync(path, token), Entropy);
        return JsonSerializer.Deserialize<Vault>(data.Value) ?? throw new IntegrityException("无法读取订阅凭据。");
    }

    private async Task SaveAsync(Vault store)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            var data = ProtectedDataMigration.Protect(JsonSerializer.Serialize(store), Entropy);
            await File.WriteAllTextAsync(temp, data);
            File.Move(temp, path, true);
        }
        finally { RecycleBin.FileIfExists(temp); }
    }
}
