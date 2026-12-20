using System.Globalization;
using MySqlConnector;
using RealmPortal.Contracts;

namespace RealmPortal.Native.Lifecycle;

public interface IDeletedCharacterReader
{
    Task<(DeletedCharacter[] Rows, int Total)> Read(DeletedCharacterQuery query, CancellationToken token);
    Task<DeletedCharacter?> Find(string realm, string guid, CancellationToken token);
}
public sealed class DeletedCharacterReader(Func<NativeOptions> options) : IDeletedCharacterReader
{
    public Task<(DeletedCharacter[] Rows, int Total)> Read(DeletedCharacterQuery query, CancellationToken token) => ReadCore(query, null, token);
    public async Task<DeletedCharacter?> Find(string realm, string guid, CancellationToken token)
    { var result = await ReadCore(new(realm), guid, token); return result.Rows.SingleOrDefault(); }
    private async Task<(DeletedCharacter[] Rows, int Total)> ReadCore(DeletedCharacterQuery query, string? exactGuid, CancellationToken token)
    {
        var o = options(); var realm = o.Realms.SingleOrDefault(x => x.Id.ToString(CultureInfo.InvariantCulture) == query.Realm) ?? throw new DemoException("A realm nem található.", 404);
        var schema = NativeOptions.Identifier(realm.CharacterDatabase); var auth = NativeOptions.Identifier(o.AuthDatabase);
        await using var connection = new MySqlConnection(o.ConnectionString); await connection.OpenAsync(token);
        var from = $" FROM {schema}.characters c LEFT JOIN {auth}.account a ON a.id=c.deleteInfos_Account WHERE c.deleteDate IS NOT NULL";
        if (exactGuid is not null) from += " AND c.guid=@guid";
        if (query.Search.Length > 0) from += " AND (LOWER(c.deleteInfos_Name) LIKE @search ESCAPE '=' OR c.guid=@searchGuid)";
        if (query.Account.Length > 0) from += " AND (LOWER(a.username) LIKE @account ESCAPE '=' OR c.deleteInfos_Account=@accountId)";
        static string Like(string value) => "%" + value.ToLowerInvariant().Replace("=", "==").Replace("%", "=%").Replace("_", "=_") + "%";
        void Bind(MySqlCommand command) {
            if (exactGuid is not null) command.Parameters.AddWithValue("@guid", uint.Parse(exactGuid, CultureInfo.InvariantCulture));
            if (query.Search.Length > 0) { command.Parameters.AddWithValue("@search", Like(query.Search)); command.Parameters.AddWithValue("@searchGuid", uint.TryParse(query.Search, out var guid) ? guid : 0); }
            if (query.Account.Length > 0) { command.Parameters.AddWithValue("@account", Like(query.Account)); command.Parameters.AddWithValue("@accountId", uint.TryParse(query.Account, out var account) ? account : 0); }
        }
        await using var count = new MySqlCommand("SELECT COUNT(*)" + from, connection); Bind(count); var total = Convert.ToInt32(await count.ExecuteScalarAsync(token), CultureInfo.InvariantCulture);
        var page = Math.Min(query.Page, Math.Max(1, (total + 24) / 25));
        var sort = query.Sort switch { "name" => "c.deleteInfos_Name", "level" => "c.level", "account" => "c.deleteInfos_Account", _ => "c.deleteDate" };
        await using var rows = new MySqlCommand("SELECT c.guid,c.deleteInfos_Name,c.deleteInfos_Account,c.level,c.`class`,c.deleteDate,a.username" + from + " ORDER BY " + sort + (query.Descending ? " DESC" : " ASC") + ",c.guid LIMIT @limit OFFSET @offset", connection); Bind(rows); rows.Parameters.AddWithValue("@limit", exactGuid is null ? 25 : 1); rows.Parameters.AddWithValue("@offset", exactGuid is null ? (page - 1) * 25 : 0);
        var result = new List<DeletedCharacter>(); await using var reader = await rows.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token)) {
            var className = reader.GetByte(4) switch { 1 => "Warrior", 2 => "Paladin", 3 => "Hunter", 4 => "Rogue", 5 => "Priest", 6 => "Death Knight", 7 => "Shaman", 8 => "Mage", 9 => "Warlock", 11 => "Druid", _ => "—" };
            result.Add(new(reader.GetUInt32(0).ToString(CultureInfo.InvariantCulture), query.Realm, reader.IsDBNull(1) ? "" : reader.GetString(1), reader.IsDBNull(2) ? "0" : reader.GetUInt32(2).ToString(CultureInfo.InvariantCulture), reader.IsDBNull(6) ? null : reader.GetString(6), reader.GetByte(3), className, DateTimeOffset.FromUnixTimeSeconds(reader.GetUInt32(5))));
        }
        return (result.ToArray(), total);
    }
}
