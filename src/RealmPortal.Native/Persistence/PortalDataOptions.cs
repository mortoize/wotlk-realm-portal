using MySqlConnector;
namespace RealmPortal.Native.Persistence;

public sealed class PortalDataOptions
{
    public string Provider { get; set; } = "MySql";
    public string ConnectionString { get; set; } = "";
    public string ServerVersion { get; set; } = "8.4.0";
    public bool ApplyMigrations { get; set; }
    public string LegacyJsonPath { get; set; } = "";

    public void Validate(NativeOptions native)
    {
        if (Provider == "Json")
        {
            if (string.IsNullOrWhiteSpace(native.StatePath)) throw new InvalidOperationException("Json storage requires Native:StatePath.");
            return;
        }
        if (Provider != "MySql" || !Version.TryParse(ServerVersion, out _)) throw new InvalidOperationException("Unsupported portal storage provider or server version.");
        if(string.IsNullOrWhiteSpace(ConnectionString))throw new InvalidOperationException("PortalData:ConnectionString is required for MySql storage.");
        var connection = new MySqlConnectionStringBuilder(ConnectionString);
        NativeOptions.Identifier(connection.Database);
        var gameDatabases = native.Realms.SelectMany(r => new[] { r.CharacterDatabase, r.WorldDatabase, r.PlayerbotsDatabase }).Append(native.AuthDatabase).Concat(new[]{"mysql","information_schema","performance_schema","sys"});
        if (string.IsNullOrWhiteSpace(connection.Server) || string.IsNullOrWhiteSpace(connection.UserID) || gameDatabases.Contains(connection.Database, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Portal data needs its own database and database identity, separate from game databases.");
    }
}

public interface IPortalDocumentStore
{
    Task InitializeAsync(CancellationToken token = default);
    Task<NativePortalDocument> ReadAsync(bool configurationOnly = false, CancellationToken token = default);
    Task UpdateAsync(Action<NativePortalDocument> change, CancellationToken token = default);
}
