using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MySqlConnector;
namespace RealmPortal.Native.Store;

public static class StoreSourceVersion
{
    public const string ImporterVersion="store-source-20261216-v3-team-loot";
    public static string Fingerprint(IEnumerable<(string Name,string Hash)> updates,IEnumerable<(string Name,string Hash)> files)=>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            ImporterVersion,Updates=updates.OrderBy(x=>x.Name,StringComparer.Ordinal).Select(x=>new{x.Name,x.Hash}).ToArray(),
            Dbc=files.OrderBy(x=>x.Name,StringComparer.Ordinal).Select(x=>new{x.Name,x.Hash}).ToArray()
        }))));
    public static async Task<string> ReadAsync(Func<CancellationToken,Task<MySqlConnection>> open,string world,string dbcRoot,CancellationToken token)
    {
        var updates=new List<(string,string)>();
        await using(var connection=await open(token))
        {
            await using var command=new MySqlCommand("SELECT name,hash FROM "+NativeOptions.Identifier(world)+".updates ORDER BY name",connection){CommandTimeout=10};
            await using var rows=await command.ExecuteReaderAsync(token);
            while(await rows.ReadAsync(token))
            {
                if(updates.Count>=20000)throw new InvalidDataException("World update inventory is too large.");
                updates.Add((rows.GetString(0),rows.GetString(1)));
            }
            await rows.DisposeAsync();
            updates.Add(("portal-context:ToC",await StoreScriptSources.ContextAsync(connection,null,world,token)));
        }
        var files=new List<(string,string)>();
        foreach(var name in new[]{"Spell","ItemExtendedCost","AreaTable","Map"})
        {
            var file=new[]{Path.Combine(dbcRoot,name+".dbc"),Path.Combine(dbcRoot,"enUS",name+".dbc"),Path.Combine(dbcRoot,"enus",name+".dbc")}.FirstOrDefault(File.Exists);
            if(file is null){files.Add((name,"missing"));continue;}
            await using var stream=File.OpenRead(file);files.Add((name,Convert.ToHexString(await SHA256.HashDataAsync(stream,token))));
        }
        return Fingerprint(updates,files);
    }
}
