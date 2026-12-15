using System.Buffers.Binary;
namespace RealmPortal.Native;

/// <summary>Reads the server's own optional WDBC achievement points; no game data is shipped.</summary>
public sealed class NativeDbc
{
    public NativeArmoryData Armory {get;}
    public IReadOnlyDictionary<uint,uint> AchievementPoints { get; }
    public bool HasAchievements => AchievementPoints.Count > 0;
    public NativeDbc(string root)
    {
        Armory=new(root);
        var points = new Dictionary<uint,uint>();
        if(!string.IsNullOrEmpty(root))
        {
            var file = new[]{Path.Combine(root,"Achievement.dbc"),Path.Combine(root,"enUS","Achievement.dbc"),Path.Combine(root,"enus","Achievement.dbc")}.FirstOrDefault(File.Exists);
            if(file is not null)
            {
                using var stream=File.OpenRead(file); using var reader=new BinaryReader(stream);
                if(reader.ReadUInt32()!=0x43424457) throw new InvalidDataException("Invalid Achievement.dbc signature.");
                var count=reader.ReadUInt32();var fields=reader.ReadUInt32();var size=reader.ReadUInt32();var strings=reader.ReadUInt32();
                if(count>100000 || fields<62 || size!=fields*4 || 20L+(long)count*size+strings!=stream.Length) throw new InvalidDataException("Invalid Achievement.dbc structure.");
                for(var i=0;i<count;i++){var record=reader.ReadBytes((int)size);points[BinaryPrimitives.ReadUInt32LittleEndian(record)]=BinaryPrimitives.ReadUInt32LittleEndian(record.AsSpan(39*4));}
            }
        }
        AchievementPoints=points;
    }
    internal string PointsCase => string.Join(' ',AchievementPoints.Where(p=>p.Value>0).Select(p=>$"WHEN {p.Key} THEN {p.Value}"));
}
