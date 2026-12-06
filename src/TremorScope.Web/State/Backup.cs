using System.Text.Json;

namespace TremorScope.Web.State;

/// <summary>記録の引き継ぎ用ファイル（JSON）。機種変更や別のブラウザーへ記録を移すときに使う。中身はこの端末に保存している形と同じ</summary>
public sealed record BackupFile(string Format, int Version, DateTime ExportedAtUtc, List<StoredSession> Sessions);

public static class Backup
{
    public const string FormatName = "tremorscope-backup";

    public static string Create(IEnumerable<Session> sessions, JsonSerializerOptions json) =>
        JsonSerializer.Serialize(new BackupFile(FormatName, 1, DateTime.UtcNow,
            sessions.OrderBy(s => s.MeasuredAtUtc).Select(s => s.ToStored()).ToList()), json);

    /// <summary>
    /// ファイルの記録のうち、まだこの端末にないもの（同じ ID がないもの）だけを取り出す。今の記録は消さず、足すだけ。
    /// TremorScope の引き継ぎ用ファイルでなければ <see cref="FormatException"/>。
    /// </summary>
    public static (List<Session> Added, int Duplicates, int Broken) Merge(string text, IEnumerable<Session> existing, JsonSerializerOptions json)
    {
        BackupFile? file;
        try { file = JsonSerializer.Deserialize<BackupFile>(text, json); }
        catch (JsonException) { file = null; }
        if (file is null || file.Format != FormatName || file.Sessions is null)
            throw new FormatException("TremorScope の記録のファイルではありません（「記録をファイルに書き出す」で作ったファイルを選んでください）。");

        var ids = existing.Select(s => s.Id).ToHashSet();
        var added = new List<Session>();
        int duplicates = 0, broken = 0;
        foreach (var stored in file.Sessions)
        {
            if (stored is null) { broken++; continue; }
            if (!ids.Add(stored.Id)) { duplicates++; continue; }
            try { added.Add(Session.FromStored(stored)); }
            catch (Exception e) when (e is ArgumentException or FormatException or InvalidOperationException or NullReferenceException) { broken++; }
        }
        return (added, duplicates, broken);
    }
}
